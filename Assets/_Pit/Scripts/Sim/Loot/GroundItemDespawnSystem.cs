using Pit.Sim.Core;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Loot
{
    /// <summary>Removes ground items whose despawn tick has come.</summary>
    [UpdateInGroup(typeof(SimRewardGroup), OrderLast = true)]
    public partial struct GroundItemDespawnSystem : ISystem
    {
        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<GroundItem>();
            state.RequireForUpdate<SimClock>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            uint tick = SystemAPI.GetSingleton<SimClock>().Tick;
            var commands = new EntityCommandBuffer(Allocator.Temp);
            foreach (var (item, entity) in SystemAPI.Query<RefRO<GroundItem>>().WithEntityAccess())
            {
                if (tick >= item.ValueRO.DespawnTick)
                {
                    commands.DestroyEntity(entity);
                }
            }

            commands.Playback(state.EntityManager);
            commands.Dispose();
        }
    }
}
