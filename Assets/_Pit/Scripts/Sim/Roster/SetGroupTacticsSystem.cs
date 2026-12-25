using Pit.Sim.AI;
using Pit.Sim.Core;
using Pit.Sim.Skills;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Roster
{
    /// <summary>
    /// Sets a group's autobattle target mode, anywhere. A non-group or an unknown mode is rejected. Requests are applied
    /// in <see cref="GroupRequestKey"/> order (group PersistentId, then mode), so the largest of several for one group wins.
    /// A changed mode ends the chases of targets the members remember.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(SetBasicAttackUseSystem))]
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
            var members = SystemAPI.GetBufferLookup<GroupMemberEntry>(true);
            var chased = SystemAPI.GetComponentLookup<ChasedTarget>();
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

                if (!default(GroupTargetModes).IsKnown(request.Mode))
                {
                    rejections.Reject("Unknown target mode.");
                    continue;
                }

                if (i + 1 < keys.Length && requests[keys[i + 1].Index].Group == request.Group && default(GroupTargetModes).IsKnown(requests[keys[i + 1].Index].Mode))
                {
                    // A later one of the same group wins: only the last is set, and compared with what was.
                    continue;
                }

                if (request.Mode != tactics[request.Group].Mode)
                {
                    ForgetTargets(members[request.Group], ref chased);
                }

                tactics[request.Group] = new GroupTactics { Mode = request.Mode };
            }

            keys.Dispose();
            requests.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        private void ForgetTargets(DynamicBuffer<GroupMemberEntry> members, ref ComponentLookup<ChasedTarget> chased)
        {
            for (int i = 0; i < members.Length; i++)
            {
                // In the hub, or dead, a member is no unit and remembers nobody.
                if (chased.HasComponent(members[i].Character))
                {
                    chased[members[i].Character] = default;
                }
            }
        }
    }
}
