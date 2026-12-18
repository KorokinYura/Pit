using System.Collections.Generic;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Quests
{
    /// <summary>
    /// Claims finished quests, from anywhere. Objectives are checked now: Kill by its stored progress, BringItems by the
    /// stash's count, ReachLevel by the highest level among hired characters. A claim takes the brought items from the
    /// stash, adds the reward items to it, pays the reward gold, raises the active character limit, and moves the quest
    /// from the active list to the completed one. Rejects a quest that is not active or not finished,
    /// and one whose reward items don't all fit the stash once the brought items are gone: it stays finished. Requests are
    /// applied in quest id order, so two claims needing the same items are settled deterministically.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(AbandonQuestSystem))]
    public partial struct TurnInQuestSystem : ISystem
    {
        private EntityQuery _requests;
        private EntityQuery _characters;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<TurnInQuestRequest>().Build();
            _characters = SystemAPI.QueryBuilder().WithAll<Character>().Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<QuestLog>();
            state.RequireForUpdate<SharedStash>();
            state.RequireForUpdate<PlayerWallet>();
            state.RequireForUpdate<ActiveCharacterLimit>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread buffer writes; earlier jobs write inventories and levels.
            state.CompleteDependency();
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            var log = SystemAPI.GetSingletonEntity<QuestLog>();
            var stashEntity = SystemAPI.GetSingletonEntity<SharedStash>();
            // Checked through read-only lookups; the stash, the log, the wallet and the limit are taken read-write only
            // for a finished quest, so a refused claim moves no change version, but for the stash's when that is full.
            var active = SystemAPI.GetBufferLookup<ActiveQuest>(true)[log];
            var completed = SystemAPI.GetBufferLookup<CompletedQuest>(true)[log];
            var progress = new ObjectiveProgress(new InventoryEditor(SystemAPI.GetBufferLookup<InventorySlot>(true)[stashEntity], content), _characters);
            var logs = SystemAPI.GetBufferLookup<ActiveQuest>();
            var completedLogs = SystemAPI.GetBufferLookup<CompletedQuest>();
            var stashes = SystemAPI.GetBufferLookup<InventorySlot>();
            int stashCapacity = SystemAPI.GetSingleton<SharedStash>().Capacity;
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);

            var requests = _requests.ToComponentDataArray<TurnInQuestRequest>(Allocator.Temp);
            requests.Sort(new QuestIdOrder());
            for (int i = 0; i < requests.Length; i++)
            {
                var questId = requests[i].QuestId;
                int activeIndex = IndexOf(active, questId);
                if (activeIndex < 0)
                {
                    rejections.Reject(QuestRefusals.NotTaken);
                    continue;
                }

                int questIndex = content.Value.FindQuest(questId);
                if (questIndex < 0)
                {
                    rejections.Reject(QuestRefusals.Unknown);
                    continue;
                }

                ref var quest = ref content.Value.Quests[questIndex];
                if (!IsFinished(ref quest, active[activeIndex], ref progress))
                {
                    rejections.Reject(QuestRefusals.NotFinished);
                    continue;
                }

                // Back up and restore (guidelines 4.2): the rewards go in once the brought items are out, all of them or nothing.
                var stashSlots = stashes[stashEntity];
                var backup = stashSlots.ToNativeArray(Allocator.Temp);
                var stash = new InventoryEditor(stashSlots, content, stashCapacity);
                for (int o = 0; o < quest.Objectives.Length; o++)
                {
                    ref var objective = ref quest.Objectives[o];
                    if (objective.Kind == QuestObjectiveKind.BringItems)
                    {
                        stash.TryRemove(objective.ItemId, objective.Count);
                    }
                }

                bool fits = true;
                for (int r = 0; r < quest.RewardItems.Length && fits; r++)
                {
                    fits = stash.TryAdd(quest.RewardItems[r].ItemId, quest.RewardItems[r].Count) == quest.RewardItems[r].Count;
                }

                if (!fits)
                {
                    stashSlots.CopyFrom(backup);
                }

                backup.Dispose();
                if (!fits)
                {
                    rejections.Reject(QuestRefusals.StashFull);
                    continue;
                }

                SystemAPI.GetSingletonRW<PlayerWallet>().ValueRW.Gold += quest.RewardGold;
                SystemAPI.GetSingletonRW<ActiveCharacterLimit>().ValueRW.Value += quest.RewardActiveCharacterSlots;
                logs[log].RemoveAt(activeIndex);
                // A repeatable quest's next claims add nothing: only its first completion is recorded.
                if (!IsCompleted(completed, questId))
                {
                    completedLogs[log].Add(new CompletedQuest { QuestId = questId });
                }
            }

            requests.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>Kill objectives by their stored progress; the others are checked now, as items may have moved earlier in the tick.</summary>
        private bool IsFinished(ref QuestBlob quest, ActiveQuest active, ref ObjectiveProgress progress)
        {
            for (int o = 0; o < quest.Objectives.Length; o++)
            {
                ref var objective = ref quest.Objectives[o];
                int kills = o < ActiveQuest.MaxObjectives ? active.Progress[o] : 0;
                if (progress.Calculate(ref objective, kills) < objective.Count)
                {
                    return false;
                }
            }

            return true;
        }

        private int IndexOf(DynamicBuffer<ActiveQuest> active, ContentId questId)
        {
            for (int i = 0; i < active.Length; i++)
            {
                if (active[i].QuestId == questId)
                {
                    return i;
                }
            }

            return -1;
        }

        private bool IsCompleted(DynamicBuffer<CompletedQuest> completed, ContentId questId)
        {
            for (int i = 0; i < completed.Length; i++)
            {
                if (completed[i].QuestId == questId)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Requests in quest id order, never by entity index (guidelines 4.2).</summary>
        private struct QuestIdOrder : IComparer<TurnInQuestRequest>
        {
            public int Compare(TurnInQuestRequest x, TurnInQuestRequest y)
            {
                return x.QuestId.Value.CompareTo(y.QuestId.Value);
            }
        }
    }
}
