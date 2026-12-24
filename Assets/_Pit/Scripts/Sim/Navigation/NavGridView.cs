using Pit.Sim.Content;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Navigation
{
    /// <summary>
    /// Read-only view of one location's walkability grid in world space. One cell is one tile and one world unit;
    /// cell (0, 0) starts at the location origin.
    /// </summary>
    public struct NavGridView
    {
        private readonly BlobAssetReference<ContentBlob> _content;
        private readonly int _locationContentIndex;
        private readonly float2 _origin;

        public NavGridView(BlobAssetReference<ContentBlob> content, int locationContentIndex, float2 origin)
        {
            _content = content;
            _locationContentIndex = locationContentIndex;
            _origin = origin;
            Size = content.Value.Locations[locationContentIndex].Size;
        }

        public int2 Size { get; }

        public bool IsWalkable(int2 cell)
        {
            if (math.any(cell < 0) || math.any(cell >= Size))
            {
                return false;
            }

            ref var location = ref _content.Value.Locations[_locationContentIndex];
            return location.Walkable[cell.y * Size.x + cell.x];
        }

        /// <summary>True for a cell that only deep water blocks: nobody stands on it, and a shot flies over it.</summary>
        public bool IsDeepWater(int2 cell)
        {
            if (math.any(cell < 0) || math.any(cell >= Size))
            {
                return false;
            }

            ref var location = ref _content.Value.Locations[_locationContentIndex];
            return location.IsDeepWater[cell.y * Size.x + cell.x];
        }

        /// <summary>True when both cells are walkable and a path between them exists (same connected region).</summary>
        public bool AreConnected(int2 from, int2 to)
        {
            if (!IsWalkable(from) || !IsWalkable(to))
            {
                return false;
            }

            ref var regions = ref _content.Value.Locations[_locationContentIndex].Regions;
            return regions[from.y * Size.x + from.x] == regions[to.y * Size.x + to.x];
        }

        /// <summary>
        /// Whether the straight line between two places on the map crosses a cell of deep water, their own cells included. It
        /// walks the cells of the line and stops at the first one: no ray, about a read a cell.
        /// </summary>
        public bool IsDeepWaterBetween(float2 from, float2 to)
        {
            var start = from - _origin;
            var way = to - from;
            var cell = ToCell(from);
            var end = ToCell(to);
            var step = (int2)math.sign(way);
            var cellLength = 1f / math.abs(way);
            // The share of the line at which it enters the next column, and the next row.
            var next = math.select(start - cell, cell + 1 - start, way > 0f) * cellLength;
            while (!IsDeepWater(cell))
            {
                if (math.all(cell == end))
                {
                    return false;
                }

                // An axis that has arrived never steps on, so rounding can't lead past the end.
                bool isColumnNext = cell.x != end.x && (cell.y == end.y || next.x < next.y);
                if (isColumnNext)
                {
                    cell.x += step.x;
                    next.x += cellLength.x;
                }
                else
                {
                    cell.y += step.y;
                    next.y += cellLength.y;
                }
            }

            return true;
        }

        /// <summary>
        /// The cell a path leads to from <paramref name="from"/> (<see cref="AreConnected"/>) whose center is the nearest to the
        /// place: rings of growing Chebyshev radius around the place's cell, until no farther ring can hold a nearer one; of
        /// equally near ones the first, row-major inside a ring. False when <paramref name="from"/> is blocked.
        /// </summary>
        public bool TryFindConnectedCellNear(int2 from, float2 place, out int2 cell)
        {
            cell = default;
            if (!IsWalkable(from))
            {
                return false;
            }

            var middle = ToCell(place);
            float nearest = float.MaxValue;
            int maxRadius = math.cmax(Size) + math.cmax(math.abs(middle));
            // The centers of a ring are at least its radius less half a cell away from the place.
            for (int radius = 0; radius <= maxRadius && radius - 0.5f <= nearest; radius++)
            {
                for (int y = middle.y - radius; y <= middle.y + radius; y++)
                {
                    bool isWholeRow = math.abs(y - middle.y) == radius;
                    for (int x = middle.x - radius; x <= middle.x + radius; x += isWholeRow ? 1 : 2 * radius)
                    {
                        var candidate = new int2(x, y);
                        float distance = math.distance(ToWorld(candidate), place);
                        if (distance < nearest && AreConnected(from, candidate))
                        {
                            nearest = distance;
                            cell = candidate;
                        }
                    }
                }
            }

            return nearest < float.MaxValue;
        }

        public readonly int2 ToCell(float2 worldPosition)
        {
            return (int2)math.floor(worldPosition - _origin);
        }

        public readonly float2 ToWorld(int2 cell)
        {
            return _origin + cell + 0.5f;
        }

        /// <summary>
        /// The walkable cell closest to <paramref name="cell"/>: rings of growing Chebyshev radius,
        /// row-major inside a ring, so the result is deterministic.
        /// </summary>
        public bool TryFindWalkableCellNear(int2 cell, out int2 walkableCell)
        {
            int maxRadius = math.max(Size.x, Size.y) + math.max(math.abs(cell.x), math.abs(cell.y));
            for (int radius = 0; radius <= maxRadius; radius++)
            {
                for (int y = cell.y - radius; y <= cell.y + radius; y++)
                {
                    for (int x = cell.x - radius; x <= cell.x + radius; x++)
                    {
                        var candidate = new int2(x, y);
                        if (math.cmax(math.abs(candidate - cell)) != radius)
                        {
                            continue;
                        }

                        if (IsWalkable(candidate))
                        {
                            walkableCell = candidate;
                            return true;
                        }
                    }
                }
            }

            walkableCell = default;
            return false;
        }
    }
}
