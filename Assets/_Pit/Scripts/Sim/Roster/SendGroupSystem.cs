using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Movement;
using Pit.Sim.Navigation;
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
    /// Sends a group from the hub into a combat location instantly: each member becomes a unit placed in formation
    /// around the location's entry point, with full health. The hub location is not a destination: a group is in the
    /// hub while it has no location. Requests are handled in group PersistentId order, then by location id; a second
    /// request for a group sent this tick is rejected.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(DisbandGroupSystem))]
    public partial struct SendGroupSystem : ISystem
    {
        private EntityQuery _requests;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<SendGroupRequest>().Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<MovementRules>();
            state.RequireForUpdate<LocationRegistry>();
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<ColliderLibrary>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            var registry = new LocationLookup(SystemAPI.GetSingletonBuffer<LocationEntry>(true));
            var colliders = new ColliderLibraryEditor(SystemAPI.GetSingletonBuffer<ColliderLibraryEntry>());
            var groups = SystemAPI.GetComponentLookup<Group>(true);
            var locations = SystemAPI.GetComponentLookup<Location>(true);
            var entries = SystemAPI.GetBufferLookup<GroupMemberEntry>(true);
            var characters = SystemAPI.GetComponentLookup<Character>(true);
            var finalStats = SystemAPI.GetComponentLookup<FinalStats>(true);
            var persistentIds = SystemAPI.GetComponentLookup<PersistentId>(true);
            float formationGap = SystemAPI.GetSingleton<MovementRules>().FormationGap;
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);
            var units = new UnitFactory(commands);

            var requests = _requests.ToComponentDataArray<SendGroupRequest>(Allocator.Temp);
            var keys = new NativeArray<GroupRequestKey>(requests.Length, Allocator.Temp);
            for (int i = 0; i < requests.Length; i++)
            {
                keys[i] = new GroupRequestKey(requests[i].Group, requests[i].LocationId.Value, i, persistentIds);
            }

            keys.Sort();
            // The lookups show the state before this tick's sends play back.
            var sent = new NativeHashSet<Entity>(requests.Length, Allocator.Temp);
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

                // Members who died left the group; an empty group has nobody to send.
                if (entries[group].Length == 0)
                {
                    rejections.Reject("Group has no members.");
                    continue;
                }

                if (!registry.TryFindLocation(request.LocationId, locations, out var locationEntity))
                {
                    rejections.Reject("Unknown location.");
                    continue;
                }

                var location = locations[locationEntity];
                ref var locationDefinition = ref content.Value.Locations[location.ContentIndex];
                if (locationDefinition.IsHub)
                {
                    rejections.Reject("A group can't be sent to the hub; recall it instead.");
                    continue;
                }

                var map = new NavGridView(content, location.ContentIndex, location.Origin);
                var entry = location.Origin + locationDefinition.EntryPosition;
                var members = entries[group];
                float spacing = 2f * LargestRadius(members, characters, content) + formationGap;
                // Spots on walls or off the map are skipped; eight spots per ring and as many rings as members leave
                // room for everyone unless the entry is boxed in.
                int lastSpot = 8 * members.Length;
                int spot = 0;
                for (int k = 0; k < members.Length; k++)
                {
                    var character = members[k].Character;
                    ref var characterClass = ref content.Value.Classes[content.Value.FindClass(characters[character].ClassId)];
                    var position = NextFormationSpot(map, entry, spacing, ref spot, lastSpot);
                    var collider = colliders.GetUnitSphere(characterClass.BodyRadius, TeamKind.Players);
                    units.AddUnitComponents(character, location.Index, position, entry, TeamKind.Players, characterClass.BodyRadius, collider, finalStats[character].Value.MaxHp);
                }

                commands.SetComponent(group, new Group { Location = locationEntity });
                sent.Add(group);
            }

            requests.Dispose();
            keys.Dispose();
            sent.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>The largest body radius among the members' classes, so formation spots never overlap.</summary>
        private float LargestRadius(DynamicBuffer<GroupMemberEntry> members, ComponentLookup<Character> characters, BlobAssetReference<ContentBlob> content)
        {
            float radius = 0f;
            for (int k = 0; k < members.Length; k++)
            {
                int classIndex = content.Value.FindClass(characters[members[k].Character].ClassId);
                radius = math.max(radius, content.Value.Classes[classIndex].BodyRadius);
            }

            return radius;
        }

        /// <summary>
        /// The first walkable formation spot from <paramref name="spot"/> on, which then moves past it. When no spot up to
        /// <paramref name="lastSpot"/> is walkable, the walkable cell center nearest the entry (members may then share it).
        /// </summary>
        private float2 NextFormationSpot(in NavGridView map, float2 entry, float spacing, ref int spot, int lastSpot)
        {
            while (spot <= lastSpot)
            {
                var position = entry + FormationOffset(spot) * spacing;
                spot++;
                if (map.IsWalkable(map.ToCell(position)))
                {
                    return position;
                }
            }

            return map.TryFindWalkableCellNear(map.ToCell(entry), out var walkableCell) ? map.ToWorld(walkableCell) : entry;
        }

        /// <summary>
        /// The offset of a formation spot in spacing units: spot 0 is on the entry point, the next eight around it, the
        /// eight after those twice as far out, and so on; any two spots are at least one spacing apart.
        /// </summary>
        private float2 FormationOffset(int spot)
        {
            if (spot == 0)
            {
                return float2.zero;
            }

            int ring = (spot - 1) / 8 + 1;
            switch ((spot - 1) % 8)
            {
                case 0: return new float2(-1f, 0f) * ring;
                case 1: return new float2(0f, -1f) * ring;
                case 2: return new float2(-1f, -1f) * ring;
                case 3: return new float2(1f, 0f) * ring;
                case 4: return new float2(0f, 1f) * ring;
                case 5: return new float2(1f, 1f) * ring;
                case 6: return new float2(-1f, 1f) * ring;
                default: return new float2(1f, -1f) * ring;
            }
        }
    }
}
