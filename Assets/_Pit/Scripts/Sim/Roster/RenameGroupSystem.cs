using System;
using Pit.Sim.Core;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Roster
{
    /// <summary>
    /// Sets a group's name, without the spaces around it, anywhere; names need not be unique. Rejected when the group
    /// doesn't exist or no name is left. Requests are handled by the group's PersistentId, then the name; the first valid
    /// one for a group is applied and its later ones are rejected.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(SetGroupTacticsSystem))]
    public partial struct RenameGroupSystem : ISystem
    {
        private EntityQuery _requests;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<RenameGroupRequest>().Build();
            state.RequireForUpdate(_requests);
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread component writes.
            state.CompleteDependency();
            var names = SystemAPI.GetComponentLookup<GroupName>();
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);

            var requests = OrderRequests(SystemAPI.GetComponentLookup<PersistentId>(true));
            var renamed = new NativeHashSet<Entity>(requests.Length, Allocator.Temp);
            for (int r = 0; r < requests.Length; r++)
            {
                var group = requests[r].Group;
                var name = requests[r].Name;
                if (!names.HasComponent(group))
                {
                    rejections.Reject("Group does not exist.");
                    continue;
                }

                if (renamed.Contains(group))
                {
                    rejections.Reject("The group was already renamed.");
                    continue;
                }

                if (name.IsEmpty)
                {
                    rejections.Reject("A group needs a name.");
                    continue;
                }

                names[group] = new GroupName { Value = name };
                renamed.Add(group);
            }

            requests.Dispose();
            renamed.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        private NativeArray<OrderedRequest> OrderRequests(ComponentLookup<PersistentId> persistentIds)
        {
            var requests = _requests.ToComponentDataArray<RenameGroupRequest>(Allocator.Temp);
            var ordered = new NativeArray<OrderedRequest>(requests.Length, Allocator.Temp);
            for (int i = 0; i < requests.Length; i++)
            {
                var group = requests[i].Group;
                ordered[i] = new OrderedRequest
                {
                    Group = group,
                    GroupId = persistentIds.HasComponent(group) ? persistentIds[group].Value : 0,
                    Name = default(GroupNames).Trim(requests[i].Name),
                };
            }

            requests.Dispose();
            ordered.Sort();
            return ordered;
        }

        /// <summary>A request with its trimmed name, by the group's PersistentId (0 for one that doesn't exist), then the name.</summary>
        private struct OrderedRequest : IComparable<OrderedRequest>
        {
            public Entity Group;
            public ulong GroupId;
            public FixedString32Bytes Name;

            public int CompareTo(OrderedRequest other)
            {
                int order = GroupId.CompareTo(other.GroupId);
                return order != 0 ? order : Name.CompareTo(other.Name);
            }
        }
    }
}
