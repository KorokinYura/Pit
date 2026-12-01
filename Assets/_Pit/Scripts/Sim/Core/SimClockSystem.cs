using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Core
{
    /// <summary>Starts a tick: destroys the previous tick's event entities and advances the clock.</summary>
    [UpdateInGroup(typeof(SimCommandGroup), OrderFirst = true)]
    public partial struct SimClockSystem : ISystem
    {
        private EntityQuery _events;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<SimClock>();
            _events = SystemAPI.QueryBuilder().WithAll<SimEvent>().Build();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            var commands = new EntityCommandBuffer(Allocator.Temp);
            commands.DestroyEntity(_events, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();

            SystemAPI.GetSingletonRW<SimClock>().ValueRW.Tick++;
        }
    }
}
