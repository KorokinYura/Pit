using Pit.Sim.Core;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Roster
{
    /// <summary>Switches which group the player watches; Entity.Null is the hub view.</summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(RecallGroupSystem))]
    public partial struct ObserveGroupSystem : ISystem
    {
        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<ObserveGroupRequest>();
            state.RequireForUpdate<ObservedGroup>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            var groups = SystemAPI.GetComponentLookup<Group>(true);
            var observed = SystemAPI.GetSingletonRW<ObservedGroup>();
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);

            foreach (var (request, requestEntity) in SystemAPI.Query<RefRO<ObserveGroupRequest>>().WithEntityAccess())
            {
                commands.DestroyEntity(requestEntity);
                var group = request.ValueRO.Group;
                if (group != Entity.Null && !groups.HasComponent(group))
                {
                    rejections.Reject("Group does not exist.");
                    continue;
                }

                observed.ValueRW.Group = group;
            }

            commands.Playback(state.EntityManager);
            commands.Dispose();
        }
    }
}
