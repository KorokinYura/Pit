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

        public int2 ToCell(float2 worldPosition)
        {
            return (int2)math.floor(worldPosition - _origin);
        }

        public float2 ToWorld(int2 cell)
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
