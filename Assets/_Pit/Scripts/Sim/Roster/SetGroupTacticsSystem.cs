using Pit.Sim.AI;
using Pit.Sim.Core;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Roster
{
    /// <summary>
    /// Sets a group's autobattle target mode, anywhere. A non-group or an unknown mode is rejected. Requests are applied
    /// in <see cref="GroupRequestKey"/> order (group PersistentId, then mode), so the largest of several for one group wins.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(SetSearchRadiusSystem))]
    public partial struct SetGroupTacticsSystem : ISystem
    {
        private EntityQuery _requests;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<SetGroupTacticsRequest>().Build();
            state.RequireForUpdate(_requests);
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread component writes.
            state.CompleteDependency();
            var tactics = SystemAPI.GetComponentLookup<GroupTactics>();
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);

            var requests = _requests.ToComponentDataArray<SetGroupTacticsRequest>(Allocator.Temp);
            var persistentIds = SystemAPI.GetComponentLookup<PersistentId>(true);
            var keys = new NativeArray<GroupRequestKey>(requests.Length, Allocator.Temp);
            for (int i = 0; i < requests.Length; i++)
            {
                keys[i] = new GroupRequestKey(requests[i].Group, (int)requests[i].Mode, i, persistentIds);
            }

            keys.Sort();
            for (int i = 0; i < keys.Length; i++)
            {
                var request = requests[keys[i].Index];
                if (!tactics.HasComponent(request.Group))
                {
                    rejections.Reject("Only a group has a target mode.");
                    continue;
                }

                if (!IsKnown(request.Mode))
                {
                    rejections.Reject("Unknown target mode.");
                    continue;
                }

                tactics[request.Group] = new GroupTactics { Mode = request.Mode };
            }

            keys.Dispose();
            requests.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>Lists every mode by name, so a new mode is unknown here until it is added (GroupTacticsTests checks all are accepted).</summary>
        private bool IsKnown(GroupTargetMode mode)
        {
            switch (mode)
            {
                case GroupTargetMode.Defend:
                case GroupTargetMode.Focus:
                case GroupTargetMode.Spread:
                    return true;

                default:
                    return false;
            }
        }
    }
}
