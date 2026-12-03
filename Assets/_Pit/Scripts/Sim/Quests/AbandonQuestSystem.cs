using System.Collections.Generic;
using Pit.Sim.Core;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Quests
{
    /// <summary>
    /// Drops active quests from the quest log; their progress is lost. A quest that is not active is rejected. Requests are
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
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread buffer writes; quest progress and snapshots may read the quest log.
            state.CompleteDependency();
            var active = SystemAPI.GetBuffer<ActiveQuest>(SystemAPI.GetSingletonEntity<QuestLog>());
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);

            var requests = _requests.ToComponentDataArray<AbandonQuestRequest>(Allocator.Temp);
            requests.Sort(new QuestIdOrder());
            for (int i = 0; i < requests.Length; i++)
            {
                int index = IndexOf(active, requests[i]);
                if (index < 0)
                {
                    rejections.Reject("The quest is not taken.");
                    continue;
                }

                active.RemoveAt(index);
            }

            requests.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        private int IndexOf(DynamicBuffer<ActiveQuest> active, AbandonQuestRequest request)
        {
            for (int i = 0; i < active.Length; i++)
            {
                if (active[i].QuestId == request.QuestId)
                {
                    return i;
                }
            }

            return -1;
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
