using Pit.Sim.Core;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Roster
{
    /// <summary>
    /// Switches which group the player watches; Entity.Null is the hub view. Several requests in one tick are applied in
    /// group PersistentId order (the hub view first), so the last valid one in that order stays observed.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(RecallGroupSystem))]
    public partial struct ObserveGroupSystem : ISystem
    {
        private EntityQuery _requests;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<ObserveGroupRequest>().Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<ObservedGroup>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            var groups = SystemAPI.GetComponentLookup<Group>(true);
            var persistentIds = SystemAPI.GetComponentLookup<PersistentId>(true);
            var observed = SystemAPI.GetSingletonRW<ObservedGroup>();
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);

            var requests = _requests.ToComponentDataArray<ObserveGroupRequest>(Allocator.Temp);
            var keys = new NativeArray<GroupRequestKey>(requests.Length, Allocator.Temp);
            for (int i = 0; i < requests.Length; i++)
            {
                keys[i] = new GroupRequestKey(requests[i].Group, 0, i, persistentIds);
            }

            keys.Sort();
            for (int k = 0; k < keys.Length; k++)
            {
                var group = requests[keys[k].Index].Group;
                if (group != Entity.Null && !groups.HasComponent(group))
                {
                    rejections.Reject("Group does not exist.");
                    continue;
                }

                observed.ValueRW.Group = group;
            }

            requests.Dispose();
            keys.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }
    }
}
