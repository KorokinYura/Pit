using Pit.Sim.Core;
using Pit.Sim.Progression;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Roster
{
    /// <summary>
    /// Sends every hub group with a ReenterLocation back into its location: creates a SendGroupRequest, handled on the
    /// next tick, and removes the component; a group the player already sent somewhere just loses it. Runs after stats
    /// are recalculated (see ReenterLocation) and after the tick's death outcomes and level-ups.
    /// </summary>
    [UpdateInGroup(typeof(SimRewardGroup))]
    [UpdateAfter(typeof(LevelUpSystem))]
    public partial struct ReenterLocationSystem : ISystem
    {
        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<ReenterLocation>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            var commands = new EntityCommandBuffer(Allocator.Temp);
            foreach (var (reenter, current, group) in SystemAPI.Query<RefRO<ReenterLocation>, RefRO<Group>>().WithEntityAccess())
            {
                if (current.ValueRO.Location == Entity.Null)
                {
                    var request = commands.CreateEntity();
                    commands.AddComponent(request, new SendGroupRequest { Group = group, LocationId = reenter.ValueRO.LocationId });
                }

                commands.RemoveComponent<ReenterLocation>(group);
            }

            commands.Playback(state.EntityManager);
            commands.Dispose();
        }
    }
}
