using System;
using Pit.ContentAssets;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pit.Presentation.Village
{
    /// <summary>
    /// The walk spots of the drawn hub map and their links, read once per drawn map: every Zones tile with
    /// <see cref="MapTile.IsWalkSpot"/> on a walkable cell of the baked hub is a spot standing at its cell's center; two
    /// spots are linked when their centers are at most the link distance apart and the straight line between them,
    /// sampled every quarter cell, crosses only walkable cells, so a walker never walks through a building or a fence.
    /// Spots are numbered in the tilemap's order; links are kept both ways in one flat array (each spot's links from its
    /// start). A map without spots is no error: one warning, and its walkers stand at the entry. The arrays only grow.
    /// </summary>
    public sealed class WalkSpots
    {
        // A link's line between two spots' centers is checked at every quarter cell.
        private const float SampleCells = 0.25f;

        private Vector3Int[] _tileCells = Array.Empty<Vector3Int>();
        private TileBase[] _tiles = Array.Empty<TileBase>();
        private int2[] _cells = Array.Empty<int2>();
        private int[] _linkStarts = Array.Empty<int>();
        private int[] _links = Array.Empty<int>();
        private int[] _filled = Array.Empty<int>();
        private int2[] _pairs = Array.Empty<int2>();

        /// <summary>The spots read.</summary>
        public int Count { get; private set; }

        public int2 CellOf(int spot) => _cells[spot];

        /// <summary>Where a walker stands at the spot, local to the hub, in cells.</summary>
        public float2 CenterOf(int spot) => (float2)_cells[spot] + 0.5f;

        public int LinkCount(int spot) => _linkStarts[spot + 1] - _linkStarts[spot];

        /// <summary>The spot's <paramref name="link"/>-th linked spot (0 to <see cref="LinkCount"/> - 1).</summary>
        public int LinkOf(int spot, int link) => _links[_linkStarts[spot] + link];

        public bool IsLinked(int spot, int other)
        {
            for (int i = _linkStarts[spot]; i < _linkStarts[spot + 1]; i++)
            {
                if (_links[i] == other)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Reads the spots painted on <paramref name="zones"/> and links them over the baked hub's walkable cells
        /// (<paramref name="walkable"/>, row by row, <paramref name="size"/> wide and high).
        /// </summary>
        public void Build(Tilemap zones, bool[] walkable, int2 size, float linkCells)
        {
            Clear();
            ReadSpots(zones, walkable, size);
            if (Count == 0)
            {
                Debug.LogWarning("The hub's map has no walk spots on walkable cells: its walkers stand at the entry. Paint walk_spot_tile on its Zones tilemap.");
                Grow(ref _linkStarts, 1);
                _linkStarts[0] = 0;
                return;
            }

            Link(walkable, size, linkCells);
        }

        public void Clear()
        {
            Count = 0;
        }

        /// <summary>The spot whose center is nearest to a local position (the first of equals); -1 when there is none.</summary>
        public int Nearest(float2 localPosition)
        {
            int nearest = -1;
            float best = float.MaxValue;
            for (int i = 0; i < Count; i++)
            {
                float distance = math.distancesq(CenterOf(i), localPosition);
                if (distance < best)
                {
                    best = distance;
                    nearest = i;
                }
            }

            return nearest;
        }

        private void ReadSpots(Tilemap zones, bool[] walkable, int2 size)
        {
            var bounds = zones.cellBounds;
            if (bounds.size.x <= 0 || bounds.size.y <= 0 || bounds.size.z <= 0)
            {
                return;
            }

            // Both ends inclusive.
            var end = bounds.max - Vector3Int.one;
            int tileCount = zones.GetTilesRangeCount(bounds.min, end);
            Grow(ref _tileCells, tileCount);
            Grow(ref _tiles, tileCount);
            Grow(ref _cells, tileCount);
            tileCount = zones.GetTilesRangeNonAlloc(bounds.min, end, _tileCells, _tiles);
            for (int i = 0; i < tileCount; i++)
            {
                var cell = new int2(_tileCells[i].x, _tileCells[i].y);
                if (_tiles[i] is MapTile { IsWalkSpot: true } && IsWalkable(walkable, size, cell))
                {
                    _cells[Count++] = cell;
                }
            }

            // The tiles are assets; no reason to keep them referenced.
            Array.Clear(_tiles, 0, tileCount);
        }

        /// <summary>Links every clear pair: counts each spot's links, sums the starts, then files them.</summary>
        private void Link(bool[] walkable, int2 size, float linkCells)
        {
            Grow(ref _linkStarts, Count + 1);
            Array.Clear(_linkStarts, 0, Count + 1);
            // The clear pairs, each checked once (i < j, in order).
            int pairs = 0;
            for (int i = 0; i < Count; i++)
            {
                for (int j = i + 1; j < Count; j++)
                {
                    if (IsClear(i, j, walkable, size, linkCells))
                    {
                        if (pairs == _pairs.Length)
                        {
                            Array.Resize(ref _pairs, Math.Max(16, pairs * 2));
                        }

                        _pairs[pairs++] = new int2(i, j);
                        _linkStarts[i + 1]++;
                        _linkStarts[j + 1]++;
                    }
                }
            }

            for (int i = 0; i < Count; i++)
            {
                _linkStarts[i + 1] += _linkStarts[i];
            }

            Grow(ref _links, _linkStarts[Count]);
            // Each spot's links are filed in spot order: i's links to the spots before it were filed while those were i.
            Grow(ref _filled, Count);
            Array.Clear(_filled, 0, Count);
            var filled = _filled;
            for (int pair = 0; pair < pairs; pair++)
            {
                int i = _pairs[pair].x;
                int j = _pairs[pair].y;
                _links[_linkStarts[i] + filled[i]++] = j;
                _links[_linkStarts[j] + filled[j]++] = i;
            }
        }

        private bool IsClear(int from, int to, bool[] walkable, int2 size, float linkCells)
        {
            var start = CenterOf(from);
            var end = CenterOf(to);
            float distance = math.distance(start, end);
            if (distance > linkCells)
            {
                return false;
            }

            int steps = (int)math.ceil(distance / SampleCells);
            for (int step = 0; step <= steps; step++)
            {
                var point = math.lerp(start, end, steps > 0 ? (float)step / steps : 0f);
                if (!IsWalkable(walkable, size, (int2)math.floor(point)))
                {
                    return false;
                }
            }

            return true;
        }

        private bool IsWalkable(bool[] walkable, int2 size, int2 cell)
        {
            return cell.x >= 0 && cell.y >= 0 && cell.x < size.x && cell.y < size.y && walkable[cell.y * size.x + cell.x];
        }

        private void Grow<T>(ref T[] array, int length)
        {
            if (array.Length < length)
            {
                array = new T[length];
            }
        }
    }
}
