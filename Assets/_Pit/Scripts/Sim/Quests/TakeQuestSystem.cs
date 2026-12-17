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
    /// Takes quests into the quest log with zero progress, from anywhere, when QuestTakeRule allows it (the quests window
    /// asks the same rule); a refusal says QuestRefusals' words. Requests are applied in quest id order.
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
            var log = SystemAPI.GetSingletonEntity<QuestLog>();
            // Asked through read-only lookups; the log is indexed read-write only for a quest taken, so a refused take
            // moves no change version.
            var rule = new QuestTakeRule(SystemAPI.GetBufferLookup<ActiveQuest>(true)[log], SystemAPI.GetBufferLookup<CompletedQuest>(true)[log], SystemAPI.GetSingleton<SimConfig>());
            var logs = SystemAPI.GetBufferLookup<ActiveQuest>();
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);

            var requests = _requests.ToComponentDataArray<TakeQuestRequest>(Allocator.Temp);
            requests.Sort(new QuestIdOrder());
            for (int i = 0; i < requests.Length; i++)
            {
                var questId = requests[i].QuestId;
                var answer = rule.Check(questId, ref content.Value);
                if (answer != QuestTake.Allowed)
                {
                    rejections.Reject(ReasonOf(answer));
                    continue;
                }

                logs[log].Add(new ActiveQuest { QuestId = questId });
            }

            requests.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>A refusal's words; Allowed is never asked, so it has none.</summary>
        private FixedString128Bytes ReasonOf(QuestTake answer)
        {
            FixedString128Bytes reason = default;
            switch (answer)
            {
                case QuestTake.Unknown:
                    reason = QuestRefusals.Unknown;
                    break;
                case QuestTake.Taken:
                    reason = QuestRefusals.Taken;
                    break;
                case QuestTake.Completed:
                    reason = QuestRefusals.Completed;
                    break;
                case QuestTake.NeedsQuest:
                    reason = QuestRefusals.NeedsQuest;
                    break;
                case QuestTake.LogFull:
                    reason = QuestRefusals.LogFull;
                    break;
            }

            return reason;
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
