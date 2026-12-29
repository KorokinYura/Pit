using System;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Roster
{
    /// <summary>
    /// Moves a character in the hub into a hub group, where it goes last, or to the pool; a group left empty is
    /// destroyed, as by a disband. Rejected when the character or the group doesn't exist, either group is in a location
    /// or waits to go back into one after a load (ReenterLocation), the hub isn't open, the character is fallen or already there, or a move
    /// from the pool would pass the ActiveCharacterLimit. Requests are handled by the character's PersistentId, then the
    /// target's, the pool first; the first valid one for a character is applied and its later ones are rejected. The
    /// members are written in place, so a later request of the tick, and the limit, see the moves before it. A watched
    /// group left empty asks for the hub view, as DisbandGroupSystem does.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(CreateGroupSystem))]
    public partial struct MoveMemberSystem : ISystem
    {
        private EntityQuery _requests;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<MoveMemberRequest>().Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<ActiveCharacterLimit>();
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<OpenedLocations>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread component writes.
            state.CompleteDependency();
            int limit = SystemAPI.GetSingleton<ActiveCharacterLimit>().Value;
            var observed = SystemAPI.TryGetSingleton<ObservedGroup>(out var observedGroup) ? observedGroup.Group : Entity.Null;
            var members = SystemAPI.GetComponentLookup<GroupMember>();
            var entries = SystemAPI.GetBufferLookup<GroupMemberEntry>();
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

            var requests = OrderRequests(SystemAPI.GetComponentLookup<PersistentId>(true));
            var moved = new NativeHashSet<Entity>(requests.Length, Allocator.Temp);
            // Groups this tick's moves left empty; they are destroyed at the playback.
            var emptied = new NativeHashSet<Entity>(requests.Length, Allocator.Temp);
            var rules = new MoveRules
            {
                IsHubOpen = new OpenedLocationLookup(SystemAPI.GetSingletonBuffer<OpenedLocation>(true)).IsHubOpen(ref SystemAPI.GetSingleton<ContentDatabase>().Blob.Value),
                Groups = SystemAPI.GetComponentLookup<Group>(true),
                Members = members,
                Fallen = SystemAPI.GetComponentLookup<Fallen>(true),
                Reentering = SystemAPI.GetComponentLookup<ReenterLocation>(true),
                Moved = moved,
                Emptied = emptied,
            };
            for (int r = 0; r < requests.Length; r++)
            {
                var character = requests[r].Request.Character;
                var to = requests[r].Request.ToGroup;
                if (!rules.CanMove(character, to, out var reason))
                {
                    rejections.Reject(reason);
                    continue;
                }

                var from = members[character].Group;
                int activeAfter = activeCount + (to != Entity.Null ? 1 : 0) - (from != Entity.Null ? 1 : 0);
                if (activeAfter > activeCount && activeAfter > limit)
                {
                    rejections.Reject("Too many active characters.");
                    continue;
                }

                if (from != Entity.Null && RemoveMember(entries[from], character) == 0)
                {
                    emptied.Add(from);
                    commands.DestroyEntity(from);
                    if (from == observed)
                    {
                        var observe = commands.CreateEntity();
                        commands.AddComponent(observe, new ObserveGroupRequest { Group = Entity.Null });
                    }
                }

                if (to != Entity.Null)
                {
                    entries[to].Add(new GroupMemberEntry { Character = character });
                }

                members[character] = new GroupMember { Group = to };
                moved.Add(character);
                activeCount = activeAfter;
            }

            requests.Dispose();
            moved.Dispose();
            emptied.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>Takes the character out, the others keeping their order, and returns how many are left.</summary>
        private int RemoveMember(DynamicBuffer<GroupMemberEntry> members, Entity character)
        {
            for (int i = members.Length - 1; i >= 0; i--)
            {
                if (members[i].Character == character)
                {
                    members.RemoveAt(i);
                }
            }

            return members.Length;
        }

        private NativeArray<OrderedRequest> OrderRequests(ComponentLookup<PersistentId> persistentIds)
        {
            var requests = _requests.ToComponentDataArray<MoveMemberRequest>(Allocator.Temp);
            var ordered = new NativeArray<OrderedRequest>(requests.Length, Allocator.Temp);
            for (int i = 0; i < requests.Length; i++)
            {
                var request = requests[i];
                ordered[i] = new OrderedRequest
                {
                    Request = request,
                    CharacterId = persistentIds.HasComponent(request.Character) ? persistentIds[request.Character].Value : 0,
                    GroupId = persistentIds.HasComponent(request.ToGroup) ? persistentIds[request.ToGroup].Value : 0,
                };
            }

            requests.Dispose();
            ordered.Sort();
            return ordered;
        }

        /// <summary>A request with the PersistentIds it names (0 for what doesn't exist), by character, then the pool before any group.</summary>
        private struct OrderedRequest : IComparable<OrderedRequest>
        {
            public MoveMemberRequest Request;
            public ulong CharacterId;
            public ulong GroupId;

            public int CompareTo(OrderedRequest other)
            {
                int order = CharacterId.CompareTo(other.CharacterId);
                if (order != 0)
                {
                    return order;
                }

                order = (Request.ToGroup != Entity.Null).CompareTo(other.Request.ToGroup != Entity.Null);
                return order != 0 ? order : GroupId.CompareTo(other.GroupId);
            }
        }

        /// <summary>Whether a character may go to a group (Entity.Null: the pool), the limit aside, as the tick's moves so far left them.</summary>
        private struct MoveRules
        {
            public bool IsHubOpen;
            public ComponentLookup<Group> Groups;
            public ComponentLookup<GroupMember> Members;
            public ComponentLookup<Fallen> Fallen;
            public ComponentLookup<ReenterLocation> Reentering;
            public NativeHashSet<Entity> Moved;
            public NativeHashSet<Entity> Emptied;

            public bool CanMove(Entity character, Entity to, out FixedString128Bytes reason)
            {
                reason = default;
                if (!Members.HasComponent(character))
                {
                    reason = "Character does not exist.";
                    return false;
                }

                if (Moved.Contains(character))
                {
                    reason = "The character already moved.";
                    return false;
                }

                if (to != Entity.Null && (!Groups.HasComponent(to) || Emptied.Contains(to)))
                {
                    reason = "Group does not exist.";
                    return false;
                }

                var from = Members[character].Group;
                if (IsInLocation(from) || IsInLocation(to))
                {
                    reason = "Only in the village.";
                    return false;
                }

                if (!IsHubOpen)
                {
                    reason = LocationRefusals.HubClosed;
                    return false;
                }

                if (Reentering.HasComponent(from) || Reentering.HasComponent(to))
                {
                    reason = "The group is going back to its location.";
                    return false;
                }

                if (Fallen.IsComponentEnabled(character))
                {
                    reason = "A dead character can't change groups.";
                    return false;
                }

                if (from == to)
                {
                    reason = "Already in that group.";
                    return false;
                }

                return true;
            }

            private bool IsInLocation(Entity group)
            {
                return group != Entity.Null && Groups[group].Location != Entity.Null;
            }
        }
    }
}
