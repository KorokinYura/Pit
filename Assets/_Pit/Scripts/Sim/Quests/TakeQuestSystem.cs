using System.Collections.Generic;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Economy;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Quests
{
    /// <summary>
    /// Takes quests into the quest log with zero progress, from anywhere. Rejects an unknown quest, one already active, a
    /// one-time quest completed before, a quest whose required quest is not completed yet, or a full quest log
    /// (SimConfig.MaxActiveQuests). Requests are applied in quest id order.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(BuybackItemSystem))]
    public partial struct TakeQuestSystem : ISystem
    {
        private EntityQuery _requests;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<TakeQuestRequest>().Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<SimConfig>();
            state.RequireForUpdate<QuestLog>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread buffer writes; quest progress and snapshots may read the quest log.
            state.CompleteDependency();
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            int maxActive = SystemAPI.GetSingleton<SimConfig>().MaxActiveQuests;
            var log = SystemAPI.GetSingletonEntity<QuestLog>();
            var active = SystemAPI.GetBuffer<ActiveQuest>(log);
            var completed = SystemAPI.GetBuffer<CompletedQuest>(log);
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);

            var requests = _requests.ToComponentDataArray<TakeQuestRequest>(Allocator.Temp);
            requests.Sort(new QuestIdOrder());
            for (int i = 0; i < requests.Length; i++)
            {
                var questId = requests[i].QuestId;
                int questIndex = content.Value.FindQuest(questId);
                if (questIndex < 0)
                {
                    rejections.Reject("Unknown quest.");
                    continue;
                }

                ref var quest = ref content.Value.Quests[questIndex];
                if (IsActive(active, questId))
                {
                    rejections.Reject("The quest is already taken.");
                    continue;
                }

                if (!quest.IsRepeatable && IsCompleted(completed, questId))
                {
                    rejections.Reject("The quest is already completed.");
                    continue;
                }

                if (!quest.RequiredQuestId.IsNone && !IsCompleted(completed, quest.RequiredQuestId))
                {
                    rejections.Reject("The quest needs another quest completed first.");
                    continue;
                }

                if (active.Length >= maxActive)
                {
                    rejections.Reject("The quest log is full.");
                    continue;
                }

                active.Add(new ActiveQuest { QuestId = questId });
            }

            requests.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        private bool IsActive(DynamicBuffer<ActiveQuest> active, ContentId questId)
        {
            for (int i = 0; i < active.Length; i++)
            {
                if (active[i].QuestId == questId)
                {
                    return true;
                }
            }

            return false;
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
        private struct QuestIdOrder : IComparer<TakeQuestRequest>
        {
            public int Compare(TakeQuestRequest x, TakeQuestRequest y)
            {
                return x.QuestId.Value.CompareTo(y.QuestId.Value);
            }
        }
    }
}
