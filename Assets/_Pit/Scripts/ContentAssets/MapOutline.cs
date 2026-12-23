using Unity.Mathematics;

namespace Pit.ContentAssets
{
    /// <summary>
    /// Where a location's map ends for whoever looks at it: the map's rectangle, from (0, 0) to its size, with rounded
    /// corners, in the location's cells. As the screen shows the map, its left corner is (0, last y) and its right one
    /// (last x, 0), rounded by the side radius; its top (last x, last y) and its bottom (0, 0), by the end radius. Radii too
    /// big for the map (two neighbors longer than its shorter side) shrink alike until they fit. The scenery past a map is
    /// measured by it and the free camera stays within it, so both follow the same line.
    /// </summary>
    public readonly struct MapOutline
    {
        private readonly float2 _size;
        private readonly float _sideRadius;
        private readonly float _endRadius;

        public MapOutline(int2 size, float sideRadius, float endRadius)
        {
            _size = size;
            float fit = math.min(1f, math.cmin(_size) / math.max(sideRadius + endRadius, 1f));
            _sideRadius = fit * sideRadius;
            _endRadius = fit * endRadius;
        }

        /// <summary>No position on the map farther than this from its sides is past the outline.</summary>
        public float LargestRadius => math.max(_sideRadius, _endRadius);

        /// <summary>How far past the outline a position is (cells); negative on the map's side of it.</summary>
        public float Distance(float2 position)
        {
            var far = _size - position;
            float sides = math.max(PastCorner(position.x, far.y, _sideRadius), PastCorner(far.x, position.y, _sideRadius));
            float ends = math.max(PastCorner(position.x, position.y, _endRadius), PastCorner(far.x, far.y, _endRadius));
            return math.max(sides, ends);
        }

        /// <summary>The nearest position not past the outline; the position itself when it isn't.</summary>
        public float2 Clamp(float2 position)
        {
            if (Distance(position) <= 0f)
            {
                return position;
            }

            var far = _size - _sideRadius;
            if (IsPastArc(position, new float2(_sideRadius, far.y), new float2(-1f, 1f), _sideRadius, out var kept)
                || IsPastArc(position, new float2(far.x, _sideRadius), new float2(1f, -1f), _sideRadius, out kept)
                || IsPastArc(position, _endRadius, -1f, _endRadius, out kept)
                || IsPastArc(position, _size - _endRadius, 1f, _endRadius, out kept))
            {
                return kept;
            }

            return math.clamp(position, float2.zero, _size);
        }

        /// <summary>
        /// The distance past one rounded corner and the two sides that meet there, as if the map went on without end the other
        /// way, for a position this far into the map from each of them. In plain numbers: a map's entry asks for thousands.
        /// </summary>
        private float PastCorner(float inwardX, float inwardY, float radius)
        {
            float pastX = radius - inwardX;
            float pastY = radius - inwardY;
            return pastX <= 0f || pastY <= 0f ? math.max(-inwardX, -inwardY) : math.sqrt(pastX * pastX + pastY * pastY) - radius;
        }

        /// <summary>Whether a position lies past an arc (<paramref name="outward"/> is its corner's way), and its nearest place on it.</summary>
        private bool IsPastArc(float2 position, float2 center, float2 outward, float radius, out float2 kept)
        {
            var offset = position - center;
            kept = center + radius * math.normalizesafe(offset);
            // Past the arc too: a large radius's corner reaches over the map, past sides of another corner's.
            return math.all(offset * outward > 0f) && math.lengthsq(offset) > radius * radius;
        }
    }
}
