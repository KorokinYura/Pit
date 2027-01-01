using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Transforms;

namespace Pit.Sim.Quests
{
    /// <summary>
    /// Claims finished quests: from anywhere, or beside the NPC that gave the quest (QuestGivers). Objectives are checked now: Kill, TalkTo, HitEnemy,
    /// Autobattle, Craft and Visit by their stored progress, BringItems by the stash's count, ReachLevel, WearItem, LearnSkill and Hire by the hired characters. A claim takes the brought items from the
    /// stash, adds the reward items to it, or locked to the bag of the character who claims from an NPC, pays the reward gold and free hires, raises the active character limit, opens the quest's locations, and moves the quest
    /// from the active list to the completed one. The training quest after it that no NPC gives is taken with the claim, into a full log too. Rejects a quest that is not active or not finished,
    /// and one whose reward items don't all fit the stash once the brought items are gone: it stays finished. The bag
    /// has to have the room before, since the brought items free none there. Requests are
    /// applied in the order of OrderedQuestRequest, so two claims needing the same items are settled deterministically.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(AbandonQuestSystem))]
    public partial struct TurnInQuestSystem : ISystem
    {
        private EntityQuery _requests;
        private EntityQuery _characters;
        private EntityQuery _npcs;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<TurnInQuestRequest>().Build();
            _characters = SystemAPI.QueryBuilder().WithAll<Character>().Build();
            _npcs = SystemAPI.QueryBuilder().WithAll<Npc, LocalTransform, LocationId>().Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<SimConfig>();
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
            // for a finished quest, so a refused claim moves no change version, but for the stash's or the bag's when that is full.
            var config = SystemAPI.GetSingleton<SimConfig>();
            var active = SystemAPI.GetBufferLookup<ActiveQuest>(true)[log];
            var rule = new QuestTakeRule(active, SystemAPI.GetBufferLookup<CompletedQuest>(true)[log], config);
            var living = new LivingUnits(SystemAPI.GetComponentLookup<Team>(true), SystemAPI.GetComponentLookup<Dead>(true), state.EntityManager);
            var givers = new QuestGivers(new TalkRule(config), living, _npcs, SystemAPI.GetComponentLookup<Npc>(true), SystemAPI.GetComponentLookup<LocalTransform>(true), SystemAPI.GetComponentLookup<BodyRadius>(true));
            var persistentIds = SystemAPI.GetComponentLookup<PersistentId>(true);
            var progress = new ObjectiveProgress(new InventoryEditor(SystemAPI.GetBufferLookup<InventorySlot>(true)[stashEntity], content), _characters, SystemAPI.GetBufferLookup<EquipmentSlot>(true), SystemAPI.GetBufferLookup<KnownSkill>(true), SystemAPI.GetSingleton<PlayerWallet>().HiredCount, content);
            var logs = SystemAPI.GetBufferLookup<ActiveQuest>();
            var completedLogs = SystemAPI.GetBufferLookup<CompletedQuest>();
            var inventories = SystemAPI.GetBufferLookup<InventorySlot>();
            int stashCapacity = SystemAPI.GetSingleton<SharedStash>().Capacity;
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);

            var requests = _requests.ToComponentDataArray<TurnInQuestRequest>(Allocator.Temp);
            var ordered = new NativeArray<OrderedQuestRequest>(requests.Length, Allocator.Temp);
            for (int i = 0; i < requests.Length; i++)
            {
                ordered[i] = new OrderedQuestRequest(requests[i].QuestId, requests[i].Character, persistentIds);
            }

            ordered.Sort();
            for (int i = 0; i < ordered.Length; i++)
            {
                var questId = ordered[i].QuestId;
                int activeIndex = rule.IndexOf(questId);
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
                var claimer = ordered[i].Character;
                if (givers.IsFarFromGiver(claimer, ref quest))
                {
                    rejections.Reject(QuestRefusals.FarFromGiver);
                    continue;
                }

                if (!IsFinished(ref quest, active[activeIndex], ref progress))
                {
                    rejections.Reject(QuestRefusals.NotFinished);
                    continue;
                }

                if (quest.GiverId.IsNone)
                {
                    if (!TryRewardStash(ref quest, inventories[stashEntity], stashCapacity, content))
                    {
                        rejections.Reject(QuestRefusals.StashFull);
                        continue;
                    }
                }
                else
                {
                    if (!TryRewardBag(ref quest, inventories[claimer], content))
                    {
                        rejections.Reject(QuestRefusals.BagFull);
                        continue;
                    }

                    // Only now: a refused claim leaves the stash alone.
                    TakeBrought(ref quest, new InventoryEditor(inventories[stashEntity], content, stashCapacity));
                }

                ref var wallet = ref SystemAPI.GetSingletonRW<PlayerWallet>().ValueRW;
                wallet.Gold += quest.RewardGold;
                wallet.FreeHires += quest.RewardFreeHires;
                SystemAPI.GetSingletonRW<ActiveCharacterLimit>().ValueRW.Value += quest.RewardActiveCharacterSlots;
                if (quest.OpensLocations.Length > 0)
                {
                    var opener = new LocationOpener(SystemAPI.GetSingletonBuffer<OpenedLocation>());
                    for (int l = 0; l < quest.OpensLocations.Length; l++)
                    {
                        opener.Open(quest.OpensLocations[l]);
                    }
                }

                logs[log].RemoveAt(activeIndex);
                // A repeatable quest's next claims add nothing: only its first completion is recorded.
                if (!rule.IsCompleted(questId))
                {
                    completedLogs[log].Add(new CompletedQuest { QuestId = questId });
                }

                TakeNextStep(questId, rule, logs[log], ref content.Value);
            }

            requests.Dispose();
            ordered.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>The log's limit never stops it: nobody could give it later.</summary>
        private void TakeNextStep(ContentId claimed, in QuestTakeRule rule, DynamicBuffer<ActiveQuest> active, ref ContentBlob content)
        {
            for (int q = 0; q < content.Quests.Length; q++)
            {
                ref var quest = ref content.Quests[q];
                if (quest.FollowsByItself && quest.RequiredQuestId == claimed && !rule.IsTaken(quest.Id) && !rule.IsCompleted(quest.Id))
                {
                    active.Add(new ActiveQuest { QuestId = quest.Id });
                }
            }
        }

        /// <summary>The brought items out of the stash and all the reward items into it, or nothing.</summary>
        private bool TryRewardStash(ref QuestBlob quest, DynamicBuffer<InventorySlot> slots, int capacity, BlobAssetReference<ContentBlob> content)
        {
            // Back up and restore (guidelines 4.2): the rewards go in once the brought items are out, all of them or nothing.
            var backup = slots.ToNativeArray(Allocator.Temp);
            var stash = new InventoryEditor(slots, content, capacity);
            TakeBrought(ref quest, stash);
            bool fits = true;
            for (int r = 0; r < quest.RewardItems.Length && fits; r++)
            {
                fits = stash.TryAdd(quest.RewardItems[r].ItemId, quest.RewardItems[r].Count) == quest.RewardItems[r].Count;
            }

            if (!fits)
            {
                slots.CopyFrom(backup);
            }

            backup.Dispose();
            return fits;
        }

        /// <summary>All the reward items into the bag, locked, or nothing.</summary>
        private bool TryRewardBag(ref QuestBlob quest, DynamicBuffer<InventorySlot> slots, BlobAssetReference<ContentBlob> content)
        {
            var backup = slots.ToNativeArray(Allocator.Temp);
            var bag = new InventoryEditor(slots, content);
            bool fits = true;
            for (int r = 0; r < quest.RewardItems.Length && fits; r++)
            {
                fits = bag.TryAddLocked(quest.RewardItems[r].ItemId, quest.RewardItems[r].Count) == quest.RewardItems[r].Count;
            }

            if (!fits)
            {
                slots.CopyFrom(backup);
            }

            backup.Dispose();
            return fits;
        }

        private void TakeBrought(ref QuestBlob quest, InventoryEditor stash)
        {
            for (int o = 0; o < quest.Objectives.Length; o++)
            {
                ref var objective = ref quest.Objectives[o];
                if (objective.Kind == QuestObjectiveKind.BringItems)
                {
                    stash.TryRemove(objective.ItemId, objective.Count);
                }
            }
        }

        /// <summary>What is counted (kills, talks, hits, crafts, visits) by its stored progress; the others are checked now, as items may have moved earlier in the tick.</summary>
        private bool IsFinished(ref QuestBlob quest, ActiveQuest active, ref ObjectiveProgress progress)
        {
            for (int o = 0; o < quest.Objectives.Length; o++)
            {
                ref var objective = ref quest.Objectives[o];
                int counted = o < ActiveQuest.MaxObjectives ? active.Progress[o] : 0;
                if (progress.Calculate(ref objective, counted) < objective.Count)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
