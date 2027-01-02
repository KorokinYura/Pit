using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Movement;
using Pit.Sim.Physics;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Roster
{
    /// <summary>
    /// Takes a group through a passage at once: the living members stand in formation around the target's entry as they are
    /// (UnitFactory.MoveUnit), nobody healed, a swing or a charge broken off (ActionBreaker: ChargeSystem gives the collider back), and the bodies of the fallen lie on the next spots of it (FallenMembers.Move).
    /// A passage to a boss location takes a key and begins a run that leads back here (BossRuns); without one, since another
    /// group may have spent it on the way, the group stays and the player is told. The end of such a run (LeaveRunRequest) is the same move
    /// to the location it came from, whether the hub is open or not.
    /// A request whose group has left the passage's location or the run since, or has nobody alive, is dropped without a word: nobody
    /// asked for anything that could still be done. Requests are handled in group PersistentId order, one a group. Runs
    /// after sends, which so take the last key first, and recalls, which win a tie, and before RejoinGroupSystem, so who rejoins
    /// rises at the new entry.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(RecallGroupSystem))]
    public partial struct UsePassageSystem : ISystem
    {
        private EntityQuery _requests;
        private EntityQuery _passageRequests;
        private EntityQuery _leaveRequests;
        private LocationArchetypes _archetypes;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAny<UsePassageRequest, LeaveRunRequest>().Build();
            _passageRequests = SystemAPI.QueryBuilder().WithAll<UsePassageRequest>().Build();
            _leaveRequests = SystemAPI.QueryBuilder().WithAll<LeaveRunRequest>().Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<MovementRules>();
            state.RequireForUpdate<LocationRegistry>();
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<ColliderLibrary>();
            state.RequireForUpdate<SimConfig>();
            state.RequireForUpdate<SimClock>();
            state.RequireForUpdate<SharedStash>();
            _archetypes = new LocationArchetypes(state.EntityManager);
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            state.CompleteDependency();
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            var registry = new LocationLookup(SystemAPI.GetSingletonBuffer<LocationEntry>(true));
            var groups = SystemAPI.GetComponentLookup<Group>(true);
            var passages = SystemAPI.GetComponentLookup<Passage>(true);
            var locations = SystemAPI.GetComponentLookup<Location>(true);
            var begun = SystemAPI.GetComponentLookup<BossRun>(true);
            var entries = SystemAPI.GetBufferLookup<GroupMemberEntry>(true);
            var fallen = SystemAPI.GetComponentLookup<Fallen>(true);
            var persistentIds = SystemAPI.GetComponentLookup<PersistentId>(true);
            var actions = new ActionBreaker(SystemAPI.GetComponentLookup<Swing>(), SystemAPI.GetComponentLookup<Charge>());
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);
            var units = new UnitFactory(commands);
            var fallenMembers = new FallenMembers(commands, fallen);
            var colliders = new ColliderLibraryEditor(SystemAPI.GetSingletonBuffer<ColliderLibraryEntry>());
            var formation = new EntryFormation(
                content,
                colliders,
                units,
                SystemAPI.GetComponentLookup<Character>(true),
                SystemAPI.GetComponentLookup<FinalStats>(true),
                SystemAPI.GetSingleton<MovementRules>().FormationGap);

            var runs = new BossRuns(
                state.EntityManager,
                commands,
                content,
                SystemAPI.GetSingletonEntity<LocationRegistry>(),
                registry,
                locations,
                begun,
                new BossKeys(state.EntityManager, SystemAPI.GetSingletonEntity<SharedStash>()),
                new LocationFactory(commands, colliders, content, _archetypes, SystemAPI.GetSingleton<SimConfig>()),
                SystemAPI.GetSingleton<SimClock>().Tick);

            var requests = ReadRequests();
            var keys = new NativeArray<GroupRequestKey>(requests.Length, Allocator.Temp);
            for (int i = 0; i < requests.Length; i++)
            {
                int passageIndex = passages.TryGetComponent(requests[i].Passage, out var passage) ? passage.Index : 0;
                keys[i] = new GroupRequestKey(requests[i].Group, passageIndex, i, persistentIds);
            }

            keys.Sort();
            // The lookups show the state before this tick's moves play back.
            var moved = new NativeHashSet<Entity>(requests.Length, Allocator.Temp);
            var living = new NativeList<Entity>(8, Allocator.Temp);
            var lying = new NativeList<Entity>(8, Allocator.Temp);
            var livingSpots = new NativeList<float2>(8, Allocator.Temp);
            var lyingSpots = new NativeList<float2>(8, Allocator.Temp);
            for (int r = 0; r < keys.Length; r++)
            {
                var request = requests[keys[r].Index];
                if (moved.Contains(request.Group) || !groups.TryGetComponent(request.Group, out var group) || !locations.TryGetComponent(group.Location, out var left))
                {
                    continue;
                }

                Entity target;
                if (request.IsEndOfRun)
                {
                    if (!TryFindWayBack(request.Group, group.Location, begun, registry, out target))
                    {
                        continue;
                    }
                }
                else if (!IsThere(ref state, request.Passage, left, passages) || !registry.TryFindLocation(passages[request.Passage].Target, locations, out target))
                {
                    continue;
                }

                Split(entries[request.Group], fallen, living, lying);
                if (living.IsEmpty)
                {
                    continue;
                }

                var location = locations[target];
                if (content.Value.Locations[location.ContentIndex].IsBossLocation && !runs.TryBegin(request.Group, location.ContentIndex, left.Index, out target, out location))
                {
                    rejections.Reject(LocationRefusals.NoKey);
                    continue;
                }

                livingSpots.Clear();
                lyingSpots.Clear();
                formation.PickSpots(living.AsArray(), livingSpots, lying.AsArray(), lyingSpots, location);
                for (int i = 0; i < living.Length; i++)
                {
                    actions.Break(living[i]);
                    units.MoveUnit(living[i], location.Index, livingSpots[i], formation.EntryOf(location));
                }

                for (int i = 0; i < lying.Length; i++)
                {
                    fallenMembers.Move(lying[i], location.Index, lyingSpots[i]);
                }

                commands.SetComponent(request.Group, new Group { Location = target });
                moved.Add(request.Group);
            }

            runs.Dispose();
            requests.Dispose();
            keys.Dispose();
            moved.Dispose();
            living.Dispose();
            lying.Dispose();
            livingSpots.Dispose();
            lyingSpots.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>Both kinds as one list, so that one order holds for them.</summary>
        private NativeList<MoveRequest> ReadRequests()
        {
            var requests = new NativeList<MoveRequest>(4, Allocator.Temp);
            var passages = _passageRequests.ToComponentDataArray<UsePassageRequest>(Allocator.Temp);
            for (int i = 0; i < passages.Length; i++)
            {
                requests.Add(new MoveRequest { Group = passages[i].Group, Passage = passages[i].Passage });
            }

            var leaves = _leaveRequests.ToComponentDataArray<LeaveRunRequest>(Allocator.Temp);
            for (int i = 0; i < leaves.Length; i++)
            {
                requests.Add(new MoveRequest { Group = leaves[i].Group, IsEndOfRun = true });
            }

            passages.Dispose();
            leaves.Dispose();
            return requests;
        }

        /// <summary>Whether the passage exists and is in the location the group is in.</summary>
        private bool IsThere(ref SystemState state, Entity passage, in Location left, ComponentLookup<Passage> passages)
        {
            return passages.HasComponent(passage) && state.EntityManager.GetSharedComponent<LocationId>(passage).Index == left.Index;
        }

        /// <summary>Where the group came from through a passage; false when it is in no run of its own or came from the hub.</summary>
        private bool TryFindWayBack(Entity group, Entity den, ComponentLookup<BossRun> begun, LocationLookup registry, out Entity target)
        {
            target = Entity.Null;
            if (!begun.TryGetComponent(den, out var run) || !begun.IsComponentEnabled(den) || run.Group != group || run.ReturnIndex == BossRun.FromHub)
            {
                return false;
            }

            target = registry.GetLocation(run.ReturnIndex);
            return true;
        }

        /// <summary>The group's members in its order: who lives and who lies.</summary>
        private void Split(DynamicBuffer<GroupMemberEntry> members, ComponentLookup<Fallen> fallen, NativeList<Entity> living, NativeList<Entity> lying)
        {
            living.Clear();
            lying.Clear();
            for (int i = 0; i < members.Length; i++)
            {
                var character = members[i].Character;
                if (fallen.IsComponentEnabled(character))
                {
                    lying.Add(character);
                }
                else
                {
                    living.Add(character);
                }
            }
        }

        /// <summary>A UsePassageRequest, or a LeaveRunRequest, which names no passage.</summary>
        private struct MoveRequest
        {
            public Entity Group;
            public Entity Passage;
            public bool IsEndOfRun;
        }
    }
}
