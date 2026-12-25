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
        private const int BesideCount = 8;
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

        /// <summary>True for a cell that something low blocks, deep water or a fence: nobody stands on it, and a shot flies over it.</summary>
        public bool IsLow(int2 cell)
        {
            if (math.any(cell < 0) || math.any(cell >= Size))
            {
                return false;
            }

            ref var location = ref _content.Value.Locations[_locationContentIndex];
            return location.IsLow[cell.y * Size.x + cell.x];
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

        /// <summary>
        /// Of the cells beside the place's cell that a path leads to from <paramref name="from"/>, on that cell's side of it, the one whose
        /// center is the nearest to the place. Its side are the cells that follow each other round the place's cell from the one nearest to
        /// <paramref name="from"/> (of two equally near, the one nearer to the place), up to the next blocked one either way. False when there is none.
        /// </summary>
        public bool TryFindConnectedCellBeside(int2 from, float2 place, out int2 cell)
        {
            cell = default;
            var middle = ToCell(place);
            int first = -1;
            float nearest = float.MaxValue;
            float nearestToPlace = float.MaxValue;
            for (int i = 0; i < BesideCount; i++)
            {
                var candidate = middle + StepBeside(i);
                float distance = math.distancesq(from, candidate);
                float distanceToPlace = math.distancesq(ToWorld(candidate), place);
                if ((distance < nearest || (distance == nearest && distanceToPlace < nearestToPlace)) && AreConnected(from, candidate))
                {
                    first = i;
                    nearest = distance;
                    nearestToPlace = distanceToPlace;
                }
            }

            if (first < 0)
            {
                return false;
            }

            cell = middle + StepBeside(first);
            for (int way = -1; way <= 1; way += 2)
            {
                for (int i = 1; i < BesideCount; i++)
                {
                    var candidate = middle + StepBeside(first + i * way);
                    if (!IsWalkable(candidate))
                    {
                        break;
                    }

                    if (math.distancesq(ToWorld(candidate), place) < math.distancesq(ToWorld(cell), place))
                    {
                        cell = candidate;
                    }
                }
            }

            return true;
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

        /// <summary>The steps to the cells beside one, each next to the one before it, round and round: 0 is along x.</summary>
        private int2 StepBeside(int index)
        {
            math.sincos(index * 2f * math.PI / BesideCount, out float sin, out float cos);
            return (int2)math.round(new float2(cos, sin));
        }
    }
}
