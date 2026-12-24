using System;
using System.Collections.Generic;
using Unity.Mathematics;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// The tiles of a drawn map's Ground, for all who put others in their place (<see cref="WaterSurface"/>, <see cref="GroundBlend"/>):
    /// the map is read once and written once, since both cost time by the cell. <see cref="MapView"/> owns them: it reads them when
    /// nothing else changes the Ground any more, hands them on, and writes them; outside of that they are empty.
    /// </summary>
    public sealed class GroundTiles
    {
        // Instance fields (static is kept for const); a profiler recorder finds the markers by their names.
        private readonly ProfilerMarker _readMarker = new ProfilerMarker("Pit.GroundTiles.Read");
        private readonly ProfilerMarker _writeMarker = new ProfilerMarker("Pit.GroundTiles.Write");
        // The cells whose tile isn't the map's any more.
        private readonly List<int> _replaced = new List<int>();
        private Tilemap? _ground;
        // Both only grow.
        private TileBase?[] _tiles = Array.Empty<TileBase?>();
        private TileBase?[] _used = Array.Empty<TileBase?>();
        private int _count;
        private int _usedCount;

        /// <summary>The first cell of the Ground, and how many it has on each axis.</summary>
        internal int2 Start { get; private set; }

        /// <inheritdoc cref="Start"/>
        internal int2 Size { get; private set; }

        /// <summary>The tile of each cell, row by row (x first), with what was put there since the read.</summary>
        internal ReadOnlySpan<TileBase?> Tiles => new ReadOnlySpan<TileBase?>(_tiles, 0, _count);

        /// <summary>The different tiles that were read, in no order: few, so whoever looks for one kind need not go over the cells.</summary>
        internal ReadOnlySpan<TileBase?> Used => new ReadOnlySpan<TileBase?>(_used, 0, _usedCount);

        /// <summary>Reads the Ground of a drawn map, never a prefab's.</summary>
        internal void Read(Tilemap ground)
        {
            using var scope = _readMarker.Auto();
            LetGo();
            var bounds = ground.cellBounds;
            _count = bounds.size.x * bounds.size.y;
            if (_count == 0)
            {
                return;
            }

            _ground = ground;
            Start = new int2(bounds.xMin, bounds.yMin);
            Size = new int2(bounds.size.x, bounds.size.y);
            Grow(ref _tiles, _count);
            ground.GetTilesBlockNonAlloc(new BoundsInt(bounds.xMin, bounds.yMin, 0, Size.x, Size.y, 1), _tiles);
            Grow(ref _used, ground.GetUsedTilesCount());
            _usedCount = ground.GetUsedTilesNonAlloc(_used);
        }

        internal int2 CellAt(int index)
        {
            return Start + new int2(index % Size.x, index / Size.x);
        }

        /// <summary>Puts another tile in a cell: in <see cref="Tiles"/> at once, on the map with <see cref="Write"/>.</summary>
        internal void Replace(int index, TileBase tile)
        {
            _tiles[index] = tile;
            _replaced.Add(index);
        }

        /// <summary>Puts all that was replaced on the map, and lets go of it.</summary>
        internal void Write()
        {
            using var scope = _writeMarker.Auto();
            if (_ground != null && _replaced.Count > 0)
            {
                var cells = new Vector3Int[_replaced.Count];
                var tiles = new TileBase?[_replaced.Count];
                for (int i = 0; i < cells.Length; i++)
                {
                    int index = _replaced[i];
                    var cell = CellAt(index);
                    cells[i] = new Vector3Int(cell.x, cell.y, 0);
                    tiles[i] = _tiles[index];
                }

                _ground.SetTiles(cells, tiles);
            }

            LetGo();
        }

        /// <summary>The tiles are assets and the map goes with the visit; no reason to keep either referenced.</summary>
        private void LetGo()
        {
            Array.Clear(_tiles, 0, _count);
            Array.Clear(_used, 0, _usedCount);
            _replaced.Clear();
            _ground = null;
            _count = 0;
            _usedCount = 0;
            Start = default;
            Size = default;
        }

        private void Grow(ref TileBase?[] array, int count)
        {
            if (array.Length < count)
            {
                array = new TileBase?[count];
            }
        }
    }
}
