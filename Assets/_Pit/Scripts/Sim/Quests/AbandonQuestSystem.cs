using System.Collections.Generic;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Quests
{
    /// <summary>
    /// Drops active quests from the quest log; their progress is lost. A quest that is not active is rejected, and so is one of the training. Requests are
    /// applied in quest id order.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(TakeQuestSystem))]
    public partial struct AbandonQuestSystem : ISystem
    {
        private EntityQuery _requests;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<AbandonQuestRequest>().Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<QuestLog>();
            state.RequireForUpdate<SimConfig>();
            state.RequireForUpdate<ContentDatabase>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread buffer writes; quest progress and snapshots may read the quest log.
            state.CompleteDependency();
            ref var content = ref SystemAPI.GetSingleton<ContentDatabase>().Blob.Value;
            var log = SystemAPI.GetSingletonEntity<QuestLog>();
            // Checked through a read-only lookup, written only for a quest dropped: a refusal moves no change version.
            var rule = new QuestTakeRule(SystemAPI.GetBufferLookup<ActiveQuest>(true)[log], SystemAPI.GetBufferLookup<CompletedQuest>(true)[log], SystemAPI.GetSingleton<SimConfig>());
            var logs = SystemAPI.GetBufferLookup<ActiveQuest>();
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);

            var requests = _requests.ToComponentDataArray<AbandonQuestRequest>(Allocator.Temp);
            requests.Sort(new QuestIdOrder());
            for (int i = 0; i < requests.Length; i++)
            {
                int index = rule.IndexOf(requests[i].QuestId);
                if (index < 0)
                {
                    rejections.Reject(QuestRefusals.NotTaken);
                    continue;
                }

                int quest = content.FindQuest(requests[i].QuestId);
                if (quest >= 0 && content.Quests[quest].IsTraining)
                {
                    rejections.Reject(QuestRefusals.Training);
                    continue;
                }

                logs[log].RemoveAt(index);
            }

            requests.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>Requests in quest id order, never by entity index (guidelines 4.2).</summary>
        private struct QuestIdOrder : IComparer<AbandonQuestRequest>
        {
            public int Compare(AbandonQuestRequest x, AbandonQuestRequest y)
            {
                return x.QuestId.Value.CompareTo(y.QuestId.Value);
            }
        }
    }
}
