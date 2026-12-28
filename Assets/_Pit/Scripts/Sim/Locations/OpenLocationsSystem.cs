#if UNITY_EDITOR || DEVELOPMENT_BUILD
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Roster;
using Pit.Sim.Setup;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Locations
{
    /// <summary>
    /// A test tool, only in the editor and development builds: opens every location of the content, before the tick's roster
    /// commands, which then find them open. Several requests, or none closed, change nothing more.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(LocationBootstrapSystem))]
    [UpdateBefore(typeof(HireCharacterSystem))]
    public partial struct OpenLocationsSystem : ISystem
    {
        private EntityQuery _requests;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<OpenLocationsRequest>().Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<OpenedLocations>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            ref var locations = ref SystemAPI.GetSingleton<ContentDatabase>().Blob.Value.Locations;
            var opened = SystemAPI.GetSingletonBuffer<OpenedLocation>();
            for (int i = 0; i < locations.Length; i++)
            {
                if (!new OpenedLocationLookup(opened).IsOpen(locations[i].Id))
                {
                    opened.Add(new OpenedLocation { LocationId = locations[i].Id });
                }
            }

            var commands = new EntityCommandBuffer(Allocator.Temp);
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }
    }
}
#endif
