using System;
using Pit.Sim.Core;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Roster
{
    /// <summary>
    /// Creates a group in the hub from pool characters. Rejected when a character is missing or already in a
    /// group, or when the characters in groups would exceed the ActiveCharacterLimit. Requests are handled in the order
    /// of their members' PersistentIds (as listed), so which of two competing requests wins never depends on entity
    /// indices.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(HireCharacterSystem))]
    public partial struct CreateGroupSystem : ISystem
    {
        private EntityQuery _requests;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<CreateGroupRequest, CreateGroupRequestMember>().Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<PersistentIdAllocator>();
            state.RequireForUpdate<ActiveCharacterLimit>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            int limit = SystemAPI.GetSingleton<ActiveCharacterLimit>().Value;
            var ids = SystemAPI.GetSingletonRW<PersistentIdAllocator>();
            var members = SystemAPI.GetComponentLookup<GroupMember>(true);
            var requestMembers = SystemAPI.GetBufferLookup<CreateGroupRequestMember>(true);
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);

            int activeCount = 0;
            foreach (var member in SystemAPI.Query<RefRO<GroupMember>>().WithAll<Character>())
            {
                if (member.ValueRO.Group != Entity.Null)
                {
                    activeCount++;
                }
            }

            // Characters placed into groups by earlier requests in this same tick.
            var assigned = new NativeHashSet<Entity>(8, Allocator.Temp);
            var requests = OrderRequests(requestMembers, SystemAPI.GetComponentLookup<PersistentId>(true));
            for (int r = 0; r < requests.Length; r++)
            {
                var requested = requestMembers[requests[r].Request];
                if (!CanForm(requested, members, assigned, out var reason))
                {
                    rejections.Reject(reason);
                    continue;
                }

                if (activeCount + requested.Length > limit)
                {
                    rejections.Reject("Too many active characters.");
                    continue;
                }

                var group = commands.CreateEntity();
                commands.AddComponent(group, new PersistentId { Value = ids.ValueRW.Allocate() });
                commands.AddComponent(group, new Group { Location = Entity.Null });
                commands.AddComponent(group, new GroupTactics { Mode = GroupTargetMode.Defend });
                var entries = commands.AddBuffer<GroupMemberEntry>(group);
                for (int i = 0; i < requested.Length; i++)
                {
                    var character = requested[i].Character;
                    entries.Add(new GroupMemberEntry { Character = character });
                    commands.SetComponent(character, new GroupMember { Group = group });
                    assigned.Add(character);
                }

                activeCount += requested.Length;
            }

            requests.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
            assigned.Dispose();
        }

        private NativeArray<OrderedRequest> OrderRequests(BufferLookup<CreateGroupRequestMember> requestMembers, ComponentLookup<PersistentId> persistentIds)
        {
            var entities = _requests.ToEntityArray(Allocator.Temp);
            var ordered = new NativeArray<OrderedRequest>(entities.Length, Allocator.Temp);
            for (int i = 0; i < entities.Length; i++)
            {
                var request = new OrderedRequest { Request = entities[i] };
                var requested = requestMembers[entities[i]];
                for (int m = 0; m < requested.Length && request.MemberIds.Length < request.MemberIds.Capacity; m++)
                {
                    var character = requested[m].Character;
                    request.MemberIds.Add(persistentIds.HasComponent(character) ? persistentIds[character].Value : 0);
                }

                request.MemberCount = requested.Length;
                ordered[i] = request;
            }

            entities.Dispose();
            ordered.Sort();
            return ordered;
        }

        /// <summary>A request entity with its members' PersistentIds, compared as listed, then by member count.</summary>
        private struct OrderedRequest : IComparable<OrderedRequest>
        {
            public Entity Request;
            public FixedList512Bytes<ulong> MemberIds;
            public int MemberCount;

            public int CompareTo(OrderedRequest other)
            {
                int shared = math.min(MemberIds.Length, other.MemberIds.Length);
                for (int i = 0; i < shared; i++)
                {
                    int order = MemberIds[i].CompareTo(other.MemberIds[i]);
                    if (order != 0)
                    {
                        return order;
                    }
                }

                return MemberCount.CompareTo(other.MemberCount);
            }
        }

        private bool CanForm(DynamicBuffer<CreateGroupRequestMember> requested, ComponentLookup<GroupMember> members, NativeHashSet<Entity> assigned, out FixedString128Bytes reason)
        {
            reason = default;
            if (requested.Length == 0)
            {
                reason = "A group needs at least one character.";
                return false;
            }

            for (int i = 0; i < requested.Length; i++)
            {
                var character = requested[i].Character;
                if (!members.HasComponent(character))
                {
                    reason = "Character does not exist.";
                    return false;
                }

                if (members[character].Group != Entity.Null || assigned.Contains(character))
                {
                    reason = "Character is already in a group.";
                    return false;
                }

                for (int j = 0; j < i; j++)
                {
                    if (requested[j].Character == character)
                    {
                        reason = "Character is listed twice.";
                        return false;
                    }
                }
            }

            return true;
        }
    }
}
