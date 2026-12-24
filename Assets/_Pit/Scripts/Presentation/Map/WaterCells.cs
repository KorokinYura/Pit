using System;
using System.Collections.Generic;
using Pit.ContentAssets;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// Finds the waters of a drawn map, the groups of touching ground cells with one <see cref="MapTile.WaterLook"/>, and each one's
    /// bank, the dry cells beside it. A cell belongs to one water at most, a bank cell to the nearest one and on a tie to the first
    /// found, or two would draw a shore there. Keeps what it found until the next map or <see cref="Clear"/>.
    /// </summary>
    public sealed class WaterCells
    {
        private readonly List<Water> _waters = new List<Water>();
        // The waters' own cells, one water after the other.
        private readonly List<int> _found = new List<int>();
        // Found cells whose neighbors are still to be looked at.
        private readonly Stack<int> _open = new Stack<int>();
        // The map's water tiles that can't be drawn as water.
        private readonly List<MapTile> _warned = new List<MapTile>();
        // The different tiles of a drawn Ground, in no order; only grows.
        private TileBase?[] _used = Array.Empty<TileBase?>();
        // The drawn Ground's cells, row by row (x first): their tiles, what they are, and the number of the water each belongs to, 0
        // for none. These arrays only grow.
        private TileBase?[] _ground = Array.Empty<TileBase?>();
        private WaterCellKind[] _kinds = Array.Empty<WaterCellKind>();
        private int[] _numbers = Array.Empty<int>();
        // The water's cells and what lies under them, as many as the map has (SetTiles takes whole arrays); kept for the same map's next visit.
        private Vector3Int[] _cells = Array.Empty<Vector3Int>();
        private TileBase[] _unders = Array.Empty<TileBase>();

        /// <summary>The waters found, the lowest cell's first.</summary>
        internal IReadOnlyList<Water> Waters => _waters;

        /// <summary>The first cell of the drawn Ground, and how many it has on each axis.</summary>
        internal int2 Start { get; private set; }

        /// <inheritdoc cref="Start"/>
        internal int2 Size { get; private set; }

        /// <summary>
        /// Looks for the waters of a map as it is painted, their cells still on its Ground, in place of those of the map before;
        /// false when it has none. A water tile that lacks a look or an <see cref="MapTile.Under"/> that doesn't blend stays as
        /// painted, with a warning.
        /// </summary>
        internal bool Find(LocationMap map)
        {
            Clear();
            if (!HasWaterTile(map))
            {
                return false;
            }

            var bounds = map.Ground.cellBounds;
            var block = new BoundsInt(bounds.xMin, bounds.yMin, 0, bounds.size.x, bounds.size.y, 1);
            int cellCount = block.size.x * block.size.y;
            Grow(ref _ground, cellCount);
            map.Ground.GetTilesBlockNonAlloc(block, _ground);
            Start = new int2(block.xMin, block.yMin);
            Size = new int2(block.size.x, block.size.y);
            if (MarkWater(cellCount))
            {
                for (int i = 0; i < cellCount; i++)
                {
                    if (_kinds[i] != WaterCellKind.Dry && _numbers[i] == 0)
                    {
                        AddWater(i);
                    }
                }

                ReadUnders();
                // The nearer cells first: a side is nearer than a corner.
                AddBanks(false);
                AddBanks(true);
            }

            // The tiles are assets; no reason to keep them referenced.
            Array.Clear(_ground, 0, cellCount);
            _warned.Clear();
            return _waters.Count > 0;
        }

        /// <summary>Puts what lies under the found water on the map's Ground, in place of the water's tiles.</summary>
        internal void PutUnders(LocationMap map)
        {
            map.Ground.SetTiles(_cells, _unders);
        }

        /// <summary>What each cell of the drawn Ground is, row by row, for a job; the caller disposes it.</summary>
        internal NativeArray<WaterCellKind> CopyKinds(Allocator allocator)
        {
            var kinds = new NativeArray<WaterCellKind>(Size.x * Size.y, allocator, NativeArrayOptions.UninitializedMemory);
            NativeArray<WaterCellKind>.Copy(_kinds, kinds, kinds.Length);
            return kinds;
        }

        /// <summary>Whether a cell belongs to a water, the one at an index of <see cref="Waters"/>, or to its bank.</summary>
        internal bool IsOf(int water, int2 cell)
        {
            return IsInside(cell) && _numbers[IndexOf(cell)] == water + 1;
        }

        /// <summary>Whether a cell of the drawn map is shallow water, waded through, and how that looks.</summary>
        internal bool TryGetShallow(int2 cell, out WaterLook look)
        {
            if (!IsInside(cell) || _kinds[IndexOf(cell)] != WaterCellKind.Shallow)
            {
                look = null!;
                return false;
            }

            look = _waters[_numbers[IndexOf(cell)] - 1].Look;
            return true;
        }

        /// <summary>Forgets the waters: no map is drawn.</summary>
        internal void Clear()
        {
            _waters.Clear();
            _found.Clear();
            Start = default;
            Size = default;
        }

        /// <summary>Whether any of the few different tiles of the Ground is water: a dry map's cells are never read.</summary>
        private bool HasWaterTile(LocationMap map)
        {
            Grow(ref _used, map.Ground.GetUsedTilesCount());
            int count = map.Ground.GetUsedTilesNonAlloc(_used);
            bool hasWater = false;
            for (int i = 0; i < count; i++)
            {
                hasWater |= _used[i] is MapTile tile && tile.Water != WaterDepth.None;
            }

            Array.Clear(_used, 0, count);
            return hasWater;
        }

        /// <summary>Marks the cells of water by their depth; false when none can be drawn.</summary>
        private bool MarkWater(int cellCount)
        {
            Grow(ref _kinds, cellCount);
            Grow(ref _numbers, cellCount);
            Array.Clear(_kinds, 0, cellCount);
            Array.Clear(_numbers, 0, cellCount);
            bool hasWater = false;
            TileBase? last = null;
            var lastKind = WaterCellKind.Dry;
            for (int i = 0; i < cellCount; i++)
            {
                // Most cells have their neighbor's tile.
                if (!ReferenceEquals(_ground[i], last))
                {
                    last = _ground[i];
                    lastKind = KindOf(last);
                }

                _kinds[i] = lastKind;
                hasWater |= lastKind != WaterCellKind.Dry;
            }

            return hasWater;
        }

        private WaterCellKind KindOf(TileBase? ground)
        {
            if (ground is not MapTile tile || tile.Water == WaterDepth.None)
            {
                return WaterCellKind.Dry;
            }

            if (tile.WaterLook == null || tile.Under == null || tile.Under.Blend.Length > 0)
            {
                Warn(tile);
                return WaterCellKind.Dry;
            }

            return tile.Water == WaterDepth.Shallow ? WaterCellKind.Shallow : WaterCellKind.Deep;
        }

        /// <summary>Says once a map what is wrong with a tile.</summary>
        private void Warn(MapTile tile)
        {
            if (!_warned.Contains(tile))
            {
                _warned.Add(tile);
                Debug.LogWarning($"Water tile '{tile.name}' is drawn as painted: it needs a WaterLook and, as Under, a ground tile that doesn't blend.");
            }
        }

        /// <summary>The water of a cell: all cells of its look that touch each other, also at a corner.</summary>
        private void AddWater(int start)
        {
            var look = LookAt(start);
            int number = _waters.Count + 1;
            var water = new Water { Look = look, First = int.MaxValue, End = int.MinValue };
            Take(start);
            while (_open.Count > 0)
            {
                int index = _open.Pop();
                _found.Add(index);
                Include(ref water, CellAt(index));
                int x = index % Size.x;
                int y = index / Size.x;
                for (int nearY = math.max(y - 1, 0); nearY <= math.min(y + 1, Size.y - 1); nearY++)
                {
                    for (int nearX = math.max(x - 1, 0); nearX <= math.min(x + 1, Size.x - 1); nearX++)
                    {
                        int near = nearY * Size.x + nearX;
                        if (_numbers[near] == 0 && _kinds[near] != WaterCellKind.Dry && ReferenceEquals(LookAt(near), look))
                        {
                            Take(near);
                        }
                    }
                }
            }

            _waters.Add(water);

            void Take(int index)
            {
                _numbers[index] = number;
                _open.Push(index);
            }
        }

        /// <summary>Gives the dry cells at a side of the waters' own ones, or at a corner, that no water has yet to the first one there.</summary>
        private void AddBanks(bool isAtCorners)
        {
            foreach (int index in _found)
            {
                int number = _numbers[index];
                var water = _waters[number - 1];
                var cell = CellAt(index);
                for (int side = 0; side < 4; side++)
                {
                    int step = (side & 1) * 2 - 1;
                    var way = isAtCorners ? new int2(step, (side >> 1) * 2 - 1) : (side >> 1) == 0 ? new int2(step, 0) : new int2(0, step);
                    var bank = cell + way;
                    if (!IsInside(bank) || _numbers[IndexOf(bank)] != 0)
                    {
                        continue;
                    }

                    _numbers[IndexOf(bank)] = number;
                    _kinds[IndexOf(bank)] = WaterCellKind.Bank;
                    Include(ref water, bank);
                }

                _waters[number - 1] = water;
            }
        }

        private void Include(ref Water water, int2 cell)
        {
            water.First = math.min(water.First, cell);
            water.End = math.max(water.End, cell + 1);
            water.CellCount++;
        }

        private void ReadUnders()
        {
            if (_cells.Length != _found.Count)
            {
                _cells = new Vector3Int[_found.Count];
                _unders = new TileBase[_found.Count];
            }

            for (int i = 0; i < _found.Count; i++)
            {
                int index = _found[i];
                var cell = CellAt(index);
                _cells[i] = new Vector3Int(cell.x, cell.y, 0);
                _unders[i] = ((MapTile)_ground[index]!).Under!;
            }
        }

        private WaterLook LookAt(int index)
        {
            return ((MapTile)_ground[index]!).WaterLook!;
        }

        private int2 CellAt(int index)
        {
            return Start + new int2(index % Size.x, index / Size.x);
        }

        private int IndexOf(int2 cell)
        {
            return (cell.y - Start.y) * Size.x + cell.x - Start.x;
        }

        private bool IsInside(int2 cell)
        {
            return math.all(cell >= Start & cell < Start + Size);
        }

        private void Grow<T>(ref T[] array, int count)
        {
            if (array.Length < count)
            {
                array = new T[count];
            }
        }
    }
}
