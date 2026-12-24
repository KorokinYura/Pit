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
        // The map's cells of water, row by row.
        private readonly List<int> _marked = new List<int>();
        // Found cells whose neighbors are still to be looked at.
        private readonly Stack<int> _open = new Stack<int>();
        // The map's water tiles that can't be drawn as water.
        private readonly List<MapTile> _warned = new List<MapTile>();
        // The drawn Ground's cells, row by row (x first): what they are, and the number of the water each belongs to, 0 for none.
        // These arrays only grow.
        private WaterCellKind[] _kinds = Array.Empty<WaterCellKind>();
        private int[] _numbers = Array.Empty<int>();

        /// <summary>The waters found, the lowest cell's first.</summary>
        internal IReadOnlyList<Water> Waters => _waters;

        /// <summary>The first cell of the drawn Ground, and how many it has on each axis.</summary>
        internal int2 Start { get; private set; }

        /// <inheritdoc cref="Start"/>
        internal int2 Size { get; private set; }

        /// <summary>Whether any cell of the drawn map is waded through.</summary>
        internal bool HasShallow { get; private set; }

        /// <summary>
        /// Looks for the waters of a drawn map's Ground in place of those of the map before; false when it has none. The ground is
        /// left as it is (<see cref="PutUnders"/>). A water tile that lacks a look or an <see cref="MapTile.Under"/> that doesn't blend stays as
        /// painted, with a warning.
        /// </summary>
        internal bool Find(GroundTiles ground)
        {
            Clear();
            if (!HasWaterTile(ground))
            {
                return false;
            }

            Start = ground.Start;
            Size = ground.Size;
            if (MarkWater(ground.Tiles))
            {
                foreach (int index in _marked)
                {
                    if (_numbers[index] == 0)
                    {
                        AddWater(ground, index);
                    }
                }

                // The nearer cells first: a side is nearer than a corner.
                AddBanks(false);
                AddBanks(true);
            }

            _warned.Clear();
            return _waters.Count > 0;
        }

        /// <summary>Puts what lies under the found water in the place of its tiles.</summary>
        internal void PutUnders(GroundTiles ground)
        {
            foreach (int index in _found)
            {
                ground.Replace(index, ((MapTile)ground.Tiles[index]!).Under!);
            }
        }

        /// <summary>What each cell of the drawn Ground is, row by row, for a job; the caller disposes it.</summary>
        internal NativeArray<WaterCellKind> CopyKinds(Allocator allocator)
        {
            return Copy(_kinds, allocator);
        }

        /// <summary>The number of the water each cell belongs to, its place in <see cref="Waters"/> and one more, 0 for none; as <see cref="CopyKinds"/>.</summary>
        internal NativeArray<int> CopyNumbers(Allocator allocator)
        {
            return Copy(_numbers, allocator);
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

        /// <summary>Whether something lies over the water of a cell of the drawn map, a bridge or a jetty.</summary>
        internal bool IsCovered(int2 cell)
        {
            return IsInside(cell) && _kinds[IndexOf(cell)] == WaterCellKind.Covered;
        }

        /// <summary>The number of the water a cell of the drawn map belongs to, as its own or its bank's, as <see cref="CopyNumbers"/>; 0 off the map.</summary>
        internal int NumberAt(int2 cell)
        {
            return IsInside(cell) ? _numbers[IndexOf(cell)] : 0;
        }

        /// <summary>Forgets the waters: no map is drawn.</summary>
        internal void Clear()
        {
            _waters.Clear();
            _found.Clear();
            Start = default;
            Size = default;
            HasShallow = false;
        }

        /// <summary>Whether any of the few different tiles of the Ground is water: a dry map's cells are never gone over.</summary>
        private bool HasWaterTile(GroundTiles ground)
        {
            foreach (var used in ground.Used)
            {
                if (used is MapTile tile && tile.Water != WaterDepth.None)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Marks the cells of water by their depth; false when none can be drawn.</summary>
        private bool MarkWater(ReadOnlySpan<TileBase?> tiles)
        {
            Grow(ref _kinds, tiles.Length);
            Grow(ref _numbers, tiles.Length);
            Array.Clear(_numbers, 0, tiles.Length);
            _marked.Clear();
            TileBase? last = null;
            var lastKind = WaterCellKind.Dry;
            for (int i = 0; i < tiles.Length; i++)
            {
                // Most cells have their neighbor's tile.
                if (!ReferenceEquals(tiles[i], last))
                {
                    last = tiles[i];
                    lastKind = KindOf(last);
                    HasShallow |= lastKind == WaterCellKind.Shallow;
                }

                _kinds[i] = lastKind;
                if (lastKind != WaterCellKind.Dry)
                {
                    _marked.Add(i);
                }
            }

            return _marked.Count > 0;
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

            return tile.Water switch
            {
                WaterDepth.Shallow => WaterCellKind.Shallow,
                WaterDepth.Covered => WaterCellKind.Covered,
                _ => WaterCellKind.Deep,
            };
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
        private void AddWater(GroundTiles ground, int start)
        {
            var look = LookAt(ground, start);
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
                        if (_numbers[near] == 0 && _kinds[near] != WaterCellKind.Dry && ReferenceEquals(LookAt(ground, near), look))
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

        private WaterLook LookAt(GroundTiles ground, int index)
        {
            return ((MapTile)ground.Tiles[index]!).WaterLook!;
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

        private NativeArray<T> Copy<T>(T[] cells, Allocator allocator) where T : struct
        {
            var copy = new NativeArray<T>(Size.x * Size.y, allocator, NativeArrayOptions.UninitializedMemory);
            NativeArray<T>.Copy(cells, copy, copy.Length);
            return copy;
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
