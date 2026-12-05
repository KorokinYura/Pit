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
    /// formation around the location's entry point (its home), with full health. Sending a group and rejoining its
    /// fallen members both place characters through it.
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
            ref var definition = ref _content.Value.Locations[location.ContentIndex];
            var map = new NavGridView(_content, location.ContentIndex, location.Origin);
            var entry = location.Origin + definition.EntryPosition;
            float spacing = 2f * LargestRadius(arriving) + _formationGap;
            // Spots on walls or off the map are skipped; eight spots per ring and as many rings as characters leave room
            // for everyone unless the entry is boxed in.
            int lastSpot = 8 * arriving.Length;
            int spot = 0;
            for (int i = 0; i < arriving.Length; i++)
            {
                var character = arriving[i];
                ref var characterClass = ref _content.Value.Classes[_content.Value.FindClass(_characters[character].ClassId)];
                var position = NextFormationSpot(map, entry, spacing, ref spot, lastSpot);
                var collider = _colliders.GetUnitSphere(characterClass.BodyRadius, TeamKind.Players);
                _units.AddUnitComponents(character, location.Index, position, entry, TeamKind.Players, characterClass.BodyRadius, collider, _finalStats[character].Value.MaxHp);
            }
        }

        /// <summary>The largest body radius among the characters' classes.</summary>
        private float LargestRadius(NativeArray<Entity> arriving)
        {
            float radius = 0f;
            for (int i = 0; i < arriving.Length; i++)
            {
                int classIndex = _content.Value.FindClass(_characters[arriving[i]].ClassId);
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
