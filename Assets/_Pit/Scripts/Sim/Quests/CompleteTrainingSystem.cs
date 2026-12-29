#if UNITY_EDITOR || DEVELOPMENT_BUILD
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Roster;
using Pit.Sim.Setup;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Quests
{
    /// <summary>
    /// A test tool, only in the editor and development builds: completes every quest of the training, without its rewards, and
    /// opens every location of the content, before the tick's roster commands, which then find them open. The other quests stay
    /// as they are. Several requests, or a training done already, change nothing more.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(PlayerStateBootstrapSystem))]
    [UpdateBefore(typeof(HireCharacterSystem))]
    public partial struct CompleteTrainingSystem : ISystem
    {
        private EntityQuery _requests;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<CompleteTrainingRequest>().Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<OpenedLocations>();
            state.RequireForUpdate<QuestLog>();
            state.RequireForUpdate<SimConfig>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            state.CompleteDependency();
            ref var content = ref SystemAPI.GetSingleton<ContentDatabase>().Blob.Value;
            CompleteQuests(ref state, ref content);
            var opener = new LocationOpener(SystemAPI.GetSingletonBuffer<OpenedLocation>());
            for (int i = 0; i < content.Locations.Length; i++)
            {
                opener.Open(content.Locations[i].Id);
            }

            var commands = new EntityCommandBuffer(Allocator.Temp);
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        private void CompleteQuests(ref SystemState state, ref ContentBlob content)
        {
            var log = SystemAPI.GetSingletonEntity<QuestLog>();
            var active = SystemAPI.GetBuffer<ActiveQuest>(log);
            var completed = SystemAPI.GetBuffer<CompletedQuest>(log);
            var rule = new QuestTakeRule(active, completed, SystemAPI.GetSingleton<SimConfig>());
            for (int q = 0; q < content.Quests.Length; q++)
            {
                if (!content.Quests[q].IsTraining)
                {
                    continue;
                }

                var questId = content.Quests[q].Id;
                int index = rule.IndexOf(questId);
                if (index >= 0)
                {
                    active.RemoveAt(index);
                }

                if (!rule.IsCompleted(questId))
                {
                    completed.Add(new CompletedQuest { QuestId = questId });
                }
            }
        }
    }
}
#endif
