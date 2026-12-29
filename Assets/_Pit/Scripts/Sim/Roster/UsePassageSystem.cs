using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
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
    /// A request whose group has left the passage's location since, or has nobody alive, is dropped without a word: nobody
    /// asked for anything that could still be done. Requests are handled in group PersistentId order, one a group. Runs
    /// after recalls, which win a tie, and before RejoinGroupSystem, so who rejoins rises at the new entry.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(RecallGroupSystem))]
    public partial struct UsePassageSystem : ISystem
    {
        private EntityQuery _requests;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<UsePassageRequest>().Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<MovementRules>();
            state.RequireForUpdate<LocationRegistry>();
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<ColliderLibrary>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            state.CompleteDependency();
            var registry = new LocationLookup(SystemAPI.GetSingletonBuffer<LocationEntry>(true));
            var groups = SystemAPI.GetComponentLookup<Group>(true);
            var passages = SystemAPI.GetComponentLookup<Passage>(true);
            var locations = SystemAPI.GetComponentLookup<Location>(true);
            var entries = SystemAPI.GetBufferLookup<GroupMemberEntry>(true);
            var fallen = SystemAPI.GetComponentLookup<Fallen>(true);
            var persistentIds = SystemAPI.GetComponentLookup<PersistentId>(true);
            var actions = new ActionBreaker(SystemAPI.GetComponentLookup<Swing>(), SystemAPI.GetComponentLookup<Charge>());
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var units = new UnitFactory(commands);
            var fallenMembers = new FallenMembers(commands, fallen);
            var formation = new EntryFormation(
                SystemAPI.GetSingleton<ContentDatabase>().Blob,
                new ColliderLibraryEditor(SystemAPI.GetSingletonBuffer<ColliderLibraryEntry>()),
                units,
                SystemAPI.GetComponentLookup<Character>(true),
                SystemAPI.GetComponentLookup<FinalStats>(true),
                SystemAPI.GetSingleton<MovementRules>().FormationGap);

            var requests = _requests.ToComponentDataArray<UsePassageRequest>(Allocator.Temp);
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
                if (moved.Contains(request.Group) || !IsThere(ref state, request, groups, passages, locations)
                    || !registry.TryFindLocation(passages[request.Passage].Target, locations, out var target))
                {
                    continue;
                }

                Split(entries[request.Group], fallen, living, lying);
                if (living.IsEmpty)
                {
                    continue;
                }

                var location = locations[target];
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

        /// <summary>Whether the group still exists and is in the passage's location.</summary>
        private bool IsThere(ref SystemState state, in UsePassageRequest request, ComponentLookup<Group> groups, ComponentLookup<Passage> passages, ComponentLookup<Location> locations)
        {
            return passages.HasComponent(request.Passage)
                && groups.TryGetComponent(request.Group, out var group)
                && locations.TryGetComponent(group.Location, out var location)
                && state.EntityManager.GetSharedComponent<LocationId>(request.Passage).Index == location.Index;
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
    }
}
