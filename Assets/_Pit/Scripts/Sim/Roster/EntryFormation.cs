using Pit.Sim.Content;
using Pit.Sim.Locations;
using Pit.Sim.Navigation;
using Pit.Sim.Physics;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Roster
{
    /// <summary>
    /// Records, into a command buffer, characters arriving in a location the way a group arrives: each becomes a unit in
    /// formation around the location's entry point (its home), with full health. Sending a group, joining one
    /// that is out (MoveMemberSystem) and raising its fallen members (RejoinRaise) place characters through it; a group sent with dead members (only right after a
    /// load) gets their body spots in the same formation. One character a skill raised is placed alone where it lay
    /// (<see cref="PlaceOne"/>). A group that comes through a passage stays the units it is and takes only the spots
    /// (<see cref="PickSpots"/>).
    /// </summary>
    public struct EntryFormation
    {
        private BlobAssetReference<ContentBlob> _content;
        private ColliderLibraryEditor _colliders;
        private UnitFactory _units;
        private ComponentLookup<Character> _characters;
        private ComponentLookup<FinalStats> _finalStats;
        private float _formationGap;

        public EntryFormation(BlobAssetReference<ContentBlob> content, ColliderLibraryEditor colliders, UnitFactory units, ComponentLookup<Character> characters, ComponentLookup<FinalStats> finalStats, float formationGap)
        {
            _content = content;
            _colliders = colliders;
            _units = units;
            _characters = characters;
            _finalStats = finalStats;
            _formationGap = formationGap;
        }

        /// <summary>
        /// Places the characters in order on the formation spots, from the entry point outward; spots are
        /// 2 × the largest body radius among them + the formation gap apart, so they never overlap.
        /// </summary>
        public void Place(NativeArray<Entity> arriving, in Location location)
        {
            // Nobody lies: the empty array is never read past its length and the spot list never written.
            Place(arriving, location, default, default);
        }

        /// <summary>
        /// One formation for a group arriving with dead members: the living (<paramref name="arriving"/>) are placed as
        /// units on the first spots in order, then one spot per member in <paramref name="lying"/> follows in order and is
        /// appended to <paramref name="lyingSpots"/> (world positions) for its body. The spacing counts every member's
        /// body, the lying ones too.
        /// </summary>
        public void Place(NativeArray<Entity> arriving, in Location location, NativeArray<Entity> lying, NativeList<float2> lyingSpots)
        {
            var arrivingSpots = new NativeList<float2>(arriving.Length, Allocator.Temp);
            PickSpots(arriving, arrivingSpots, lying, lyingSpots, location);
            for (int i = 0; i < arriving.Length; i++)
            {
                var stats = _finalStats[arriving[i]].Value;
                PlaceOne(arriving[i], location, arrivingSpots[i], stats.MaxHp, stats.MaxMana);
            }

            arrivingSpots.Dispose();
        }

        /// <summary>
        /// The world positions of a formation around the location's entry, appended to the lists: a spot for each of the living in
        /// order, then one for each who lies.
        /// </summary>
        public void PickSpots(NativeArray<Entity> living, NativeList<float2> livingSpots, NativeArray<Entity> lying, NativeList<float2> lyingSpots, in Location location)
        {
            var map = new NavGridView(_content, location.ContentIndex, location.Origin);
            var entry = EntryOf(location);
            float spacing = 2f * math.max(LargestRadius(living), LargestRadius(lying)) + _formationGap;
            // Spots on walls or off the map are skipped; eight spots per ring and as many rings as characters leave room
            // for everyone unless the entry is boxed in.
            int lastSpot = 8 * (living.Length + lying.Length);
            int spot = 0;
            for (int i = 0; i < living.Length; i++)
            {
                livingSpots.Add(NextFormationSpot(map, entry, spacing, ref spot, lastSpot));
            }

            for (int i = 0; i < lying.Length; i++)
            {
                lyingSpots.Add(NextFormationSpot(map, entry, spacing, ref spot, lastSpot));
            }
        }

        /// <summary>
        /// Makes one character a unit at the world position with this health and mana, its home at the location's entry point:
        /// a spot of the formation, or the place its body lay at (ReviveSystem).
        /// </summary>
        public void PlaceOne(Entity character, in Location location, float2 position, int health, int mana)
        {
            ref var characterClass = ref _content.Value.Classes[_content.Value.FindClass(_characters[character].ClassId)];
            var collider = _colliders.GetUnitSphere(characterClass.BodyRadius, TeamKind.Players);
            _units.AddUnitComponents(character, location.Index, position, EntryOf(location), TeamKind.Players, characterClass.BodyRadius, collider, health, mana);
        }

        /// <summary>The location's entry point in the world.</summary>
        public float2 EntryOf(in Location location)
        {
            return location.Origin + _content.Value.Locations[location.ContentIndex].EntryPosition;
        }

        /// <summary>The largest body radius among the characters' classes; 0 for none.</summary>
        private float LargestRadius(NativeArray<Entity> characters)
        {
            float radius = 0f;
            for (int i = 0; i < characters.Length; i++)
            {
                int classIndex = _content.Value.FindClass(_characters[characters[i]].ClassId);
                radius = math.max(radius, _content.Value.Classes[classIndex].BodyRadius);
            }

            return radius;
        }

        /// <summary>
        /// The first walkable formation spot from <paramref name="spot"/> on, which then moves past it. When no spot up to
        /// <paramref name="lastSpot"/> is walkable, the walkable cell center nearest the entry (characters may then share it).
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
