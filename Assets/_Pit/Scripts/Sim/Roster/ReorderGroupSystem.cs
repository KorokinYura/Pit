using System;
using Pit.Sim.Core;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Roster
{
    /// <summary>
    /// Sets the order of a group's members, anywhere; in a location its leader changes at once (GroupLeaders). Rejected
    /// when the group doesn't exist or the list isn't exactly its members, each once (it was made before the group
    /// changed). Requests are handled by the group's PersistentId, then the listed members'; the first valid one for a
    /// group is applied and its later ones are rejected.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(MoveMemberSystem))]
    public partial struct ReorderGroupSystem : ISystem
    {
        private EntityQuery _requests;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<ReorderGroupRequest, ReorderGroupRequestMember>().Build();
            state.RequireForUpdate(_requests);
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread buffer writes.
            state.CompleteDependency();
            var groups = SystemAPI.GetComponentLookup<Group>(true);
            var entries = SystemAPI.GetBufferLookup<GroupMemberEntry>();
            var requestMembers = SystemAPI.GetBufferLookup<ReorderGroupRequestMember>(true);
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);

            var requests = OrderRequests(requestMembers, SystemAPI.GetComponentLookup<PersistentId>(true));
            var reordered = new NativeHashSet<Entity>(requests.Length, Allocator.Temp);
            for (int r = 0; r < requests.Length; r++)
            {
                var group = requests[r].Group;
                if (!groups.HasComponent(group))
                {
                    rejections.Reject("Group does not exist.");
                    continue;
                }

                if (reordered.Contains(group))
                {
                    rejections.Reject("The group was already reordered.");
                    continue;
                }

                var members = entries[group];
                var listed = requestMembers[requests[r].Request];
                if (!AreSame(members, listed))
                {
                    rejections.Reject("The group changed.");
                    continue;
                }

                for (int i = 0; i < listed.Length; i++)
                {
                    members[i] = new GroupMemberEntry { Character = listed[i].Character };
                }

                reordered.Add(group);
            }

            requests.Dispose();
            reordered.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>Whether the list names every member exactly once and nobody else.</summary>
        private bool AreSame(DynamicBuffer<GroupMemberEntry> members, DynamicBuffer<ReorderGroupRequestMember> listed)
        {
            if (members.Length != listed.Length)
            {
                return false;
            }

            // Of the same length, so with every member listed nobody is listed twice.
            for (int i = 0; i < members.Length; i++)
            {
                if (!Lists(listed, members[i].Character))
                {
                    return false;
                }
            }

            return true;
        }

        private bool Lists(DynamicBuffer<ReorderGroupRequestMember> listed, Entity character)
        {
            for (int i = 0; i < listed.Length; i++)
            {
                if (listed[i].Character == character)
                {
                    return true;
                }
            }

            return false;
        }

        private NativeArray<OrderedRequest> OrderRequests(BufferLookup<ReorderGroupRequestMember> requestMembers, ComponentLookup<PersistentId> persistentIds)
        {
            var entities = _requests.ToEntityArray(Allocator.Temp);
            var requests = _requests.ToComponentDataArray<ReorderGroupRequest>(Allocator.Temp);
            var ordered = new NativeArray<OrderedRequest>(entities.Length, Allocator.Temp);
            for (int i = 0; i < entities.Length; i++)
            {
                var group = requests[i].Group;
                var request = new OrderedRequest
                {
                    Request = entities[i],
                    Group = group,
                    GroupId = persistentIds.HasComponent(group) ? persistentIds[group].Value : 0,
                };
                var listed = requestMembers[entities[i]];
                for (int m = 0; m < listed.Length && request.MemberIds.Length < request.MemberIds.Capacity; m++)
                {
                    var character = listed[m].Character;
                    request.MemberIds.Add(persistentIds.HasComponent(character) ? persistentIds[character].Value : 0);
                }

                request.MemberCount = listed.Length;
                ordered[i] = request;
            }

            entities.Dispose();
            requests.Dispose();
            ordered.Sort();
            return ordered;
        }

        /// <summary>A request entity with the PersistentIds it names, by group, then the members as listed, then their count.</summary>
        private struct OrderedRequest : IComparable<OrderedRequest>
        {
            public Entity Request;
            public Entity Group;
            public ulong GroupId;
            public FixedList512Bytes<ulong> MemberIds;
            public int MemberCount;

            public int CompareTo(OrderedRequest other)
            {
                int order = GroupId.CompareTo(other.GroupId);
                if (order != 0)
                {
                    return order;
                }

                int shared = math.min(MemberIds.Length, other.MemberIds.Length);
                for (int i = 0; i < shared; i++)
                {
                    order = MemberIds[i].CompareTo(other.MemberIds[i]);
                    if (order != 0)
                    {
                        return order;
                    }
                }

                return MemberCount.CompareTo(other.MemberCount);
            }
        }
    }
}
