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
    /// Sends a group from the hub into a combat location instantly: each living member becomes a unit placed in
    /// formation around the location's entry point, with full health (EntryFormation). A fallen member stays fallen,
    /// its body lying on the next spot of the same formation with its Fallen.Tick kept (FallenMembers.Fall); a hub
    /// group has fallen members only when a loaded group goes back into its location, every one of them when it was
    /// saved wiped out (then only bodies arrive). The hub location is not a destination: a group is in the hub while it
    /// has no location. A location that isn't open yet (OpenedLocation) is refused. A boss location takes a
    /// key and gives the group an instance of its own (BossRuns); without a key it is refused, after every other refusal.
    /// Requests are handled in group PersistentId order, then by location id; a second request for a group sent this tick
    /// is rejected.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(DisbandGroupSystem))]
    public partial struct SendGroupSystem : ISystem
    {
        private EntityQuery _requests;
        private LocationArchetypes _archetypes;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<SendGroupRequest>().Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<MovementRules>();
            state.RequireForUpdate<LocationRegistry>();
            state.RequireForUpdate<OpenedLocations>();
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
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            var registry = new LocationLookup(SystemAPI.GetSingletonBuffer<LocationEntry>(true));
            var opened = new OpenedLocationLookup(SystemAPI.GetSingletonBuffer<OpenedLocation>(true));
            var groups = SystemAPI.GetComponentLookup<Group>(true);
            var locations = SystemAPI.GetComponentLookup<Location>(true);
            var entries = SystemAPI.GetBufferLookup<GroupMemberEntry>(true);
            var fallen = SystemAPI.GetComponentLookup<Fallen>(true);
            var persistentIds = SystemAPI.GetComponentLookup<PersistentId>(true);
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);
            var fallenMembers = new FallenMembers(commands, fallen);
            var colliders = new ColliderLibraryEditor(SystemAPI.GetSingletonBuffer<ColliderLibraryEntry>());
            var formation = new EntryFormation(
                content,
                colliders,
                new UnitFactory(commands),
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
                SystemAPI.GetComponentLookup<BossRun>(true),
                new BossKeys(state.EntityManager, SystemAPI.GetSingletonEntity<SharedStash>()),
                new LocationFactory(commands, colliders, content, _archetypes, SystemAPI.GetSingleton<SimConfig>()),
                SystemAPI.GetSingleton<SimClock>().Tick);

            var requests = _requests.ToComponentDataArray<SendGroupRequest>(Allocator.Temp);
            var keys = new NativeArray<GroupRequestKey>(requests.Length, Allocator.Temp);
            for (int i = 0; i < requests.Length; i++)
            {
                keys[i] = new GroupRequestKey(requests[i].Group, requests[i].LocationId.Value, i, persistentIds);
            }

            keys.Sort();
            // The lookups show the state before this tick's sends play back.
            var sent = new NativeHashSet<Entity>(requests.Length, Allocator.Temp);
            var arriving = new NativeList<Entity>(8, Allocator.Temp);
            var lying = new NativeList<Entity>(8, Allocator.Temp);
            var lyingSpots = new NativeList<float2>(8, Allocator.Temp);
            for (int r = 0; r < keys.Length; r++)
            {
                var request = requests[keys[r].Index];
                var group = request.Group;
                if (!groups.HasComponent(group))
                {
                    rejections.Reject("Group does not exist.");
                    continue;
                }

                if (groups[group].Location != Entity.Null || sent.Contains(group))
                {
                    rejections.Reject("Group is already in a location.");
                    continue;
                }

                var members = entries[group];
                if (members.Length == 0)
                {
                    rejections.Reject("Group has no members to send.");
                    continue;
                }

                arriving.Clear();
                lying.Clear();
                for (int k = 0; k < members.Length; k++)
                {
                    var character = members[k].Character;
                    if (fallen.IsComponentEnabled(character))
                    {
                        lying.Add(character);
                    }
                    else
                    {
                        arriving.Add(character);
                    }
                }

                if (!registry.TryFindLocation(request.LocationId, locations, out var locationEntity))
                {
                    rejections.Reject("Unknown location.");
                    continue;
                }

                var location = locations[locationEntity];
                if (content.Value.Locations[location.ContentIndex].IsHub)
                {
                    rejections.Reject("A group can't be sent to the village; recall it instead.");
                    continue;
                }

                if (!opened.IsOpen(location.DefinitionId))
                {
                    rejections.Reject(LocationRefusals.LocationClosed);
                    continue;
                }

                if (content.Value.Locations[location.ContentIndex].IsBossLocation && !runs.TryBegin(group, location.ContentIndex, BossRun.FromHub, out locationEntity, out location))
                {
                    rejections.Reject(LocationRefusals.NoKey);
                    continue;
                }

                lyingSpots.Clear();
                formation.Place(arriving.AsArray(), location, lying.AsArray(), lyingSpots);
                for (int k = 0; k < lying.Length; k++)
                {
                    // The fall keeps its tick: the wait for Rejoin goes on from before the save.
                    var character = lying[k];
                    fallenMembers.Fall(character, fallen[character].Tick, location.Index, lyingSpots[k]);
                }

                commands.SetComponent(group, new Group { Location = locationEntity });
                sent.Add(group);
            }

            runs.Dispose();
            requests.Dispose();
            keys.Dispose();
            sent.Dispose();
            arriving.Dispose();
            lying.Dispose();
            lyingSpots.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }
    }
}
