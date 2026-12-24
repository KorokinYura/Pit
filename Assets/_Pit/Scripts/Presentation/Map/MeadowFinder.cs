using System;
using System.Collections.Generic;
using Pit.ContentAssets;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// Finds the meadows of a drawn map: the groups of touching cells with tall grass or wheat (<see cref="MapTile.Clumps"/>), and
    /// what lies in and around each, so where its edge may fray to. A sown field and a meadow of grass side by side are two: their
    /// edges differ.
    /// </summary>
    public sealed class MeadowFinder
    {
        // How many cells around its own a meadow's edge may fray into.
        private const int FrayCells = 1;
        // The most Wind.hlsl's WindBend gives.
        private const float MostBend = 2f;

        private readonly PresentationConfig _config;
        private readonly PresentationScene _scene;
        // The meadows' cells, one meadow after the other, and where each one's end.
        private readonly List<int> _found = new List<int>();
        private readonly List<int> _ends = new List<int>();
        // Found cells whose neighbors are still to be looked at.
        private readonly Stack<int> _open = new Stack<int>();
        // The drawn Decor's cells, row by row (x first), and the number of the meadow each is in, 0 for none; they only grow.
        private TileBase?[] _decor = Array.Empty<TileBase?>();
        private int[] _numbers = Array.Empty<int>();
        // The cells in and around one meadow on the other tilemaps; they only grow.
        private TileBase?[] _ground = Array.Empty<TileBase?>();
        private TileBase?[] _walls = Array.Empty<TileBase?>();

        public MeadowFinder(PresentationConfig config, PresentationScene scene)
        {
            _config = config;
            _scene = scene;
        }

        /// <summary>
        /// Adds the meadows of a map as it is painted, their cells still on its Decor, to <paramref name="meadows"/>, all their
        /// cells to <paramref name="cells"/>, and those that get a soil with it to <paramref name="soilCells"/> and
        /// <paramref name="soils"/>. Changes nothing on the map.
        /// </summary>
        internal void Find(LocationMap map, List<Meadow> meadows, List<Vector3Int> cells, List<Vector3Int> soilCells, List<TileBase> soils)
        {
            var bounds = map.Decor.cellBounds;
            var block = new BoundsInt(new Vector3Int(bounds.xMin, bounds.yMin, 0), new Vector3Int(bounds.size.x, bounds.size.y, 1));
            int cellCount = block.size.x * block.size.y;
            if (cellCount == 0)
            {
                return;
            }

            Grow(ref _decor, cellCount);
            Grow(ref _numbers, cellCount);
            Array.Clear(_numbers, 0, cellCount);
            map.Decor.GetTilesBlockNonAlloc(block, _decor);
            NumberGroups(block, cellCount);
            // Only now: what lies around a meadow may be another one, found later.
            for (int i = 0; i < _ends.Count; i++)
            {
                int start = i == 0 ? 0 : _ends[i - 1];
                meadows.Add(CreateMeadow(map, block, i + 1, start, _ends[i]));
            }

            foreach (int index in _found)
            {
                var cell = CellAt(block, index);
                cells.Add(cell);
                var soil = ((MapTile)_decor[index]!).Soil;
                if (soil != null)
                {
                    soilCells.Add(cell);
                    soils.Add(soil);
                }
            }

            // The tiles are assets; no reason to keep them referenced.
            Array.Clear(_decor, 0, cellCount);
            Array.Clear(_ground, 0, _ground.Length);
            Array.Clear(_walls, 0, _walls.Length);
        }

        private void NumberGroups(BoundsInt block, int cellCount)
        {
            _found.Clear();
            _ends.Clear();
            for (int i = 0; i < cellCount; i++)
            {
                if (_numbers[i] == 0 && _decor[i] is MapTile { Clumps: { Length: > 0 } } tile)
                {
                    FindGroup(i, block, _ends.Count + 1, tile.IsSown);
                    _ends.Add(_found.Count);
                }
            }
        }

        /// <summary>Gathers the cells of one kind that touch a cell, also at a corner, and marks them with the meadow's number.</summary>
        private void FindGroup(int start, BoundsInt block, int number, bool isSown)
        {
            Take(start);
            while (_open.Count > 0)
            {
                int cell = _open.Pop();
                _found.Add(cell);
                int x = cell % block.size.x;
                int y = cell / block.size.x;
                for (int nearY = math.max(y - 1, 0); nearY <= math.min(y + 1, block.size.y - 1); nearY++)
                {
                    for (int nearX = math.max(x - 1, 0); nearX <= math.min(x + 1, block.size.x - 1); nearX++)
                    {
                        int near = nearY * block.size.x + nearX;
                        if (_numbers[near] == 0 && _decor[near] is MapTile { Clumps: { Length: > 0 } } tile && tile.IsSown == isSown)
                        {
                            Take(near);
                        }
                    }
                }
            }

            void Take(int cell)
            {
                _numbers[cell] = number;
                _open.Push(cell);
            }
        }

        /// <summary>The meadow of the found cells from one up to another.</summary>
        private Meadow CreateMeadow(LocationMap map, BoundsInt block, int number, int start, int end)
        {
            var low = (MapTile)_decor[_found[start]]!;
            var high = low;
            var first = new int2(int.MaxValue);
            var last = new int2(int.MinValue);
            for (int i = start; i < end; i++)
            {
                var cell = CellAt(block, _found[i]);
                first = math.min(first, new int2(cell.x, cell.y));
                last = math.max(last, new int2(cell.x, cell.y));
                var tile = (MapTile)_decor[_found[i]]!;
                low = HeightOf(tile) < HeightOf(low) ? tile : low;
                high = HeightOf(tile) > HeightOf(high) ? tile : high;
            }

            first -= FrayCells;
            var past = last + 1 + FrayCells;
            // At an edge the cells within reach of the farthest foot count.
            var edge = low.IsSown ? _config.SownEdge : _config.GrassEdge;
            int margin = (int)math.ceil(math.max(edge.Reach, _config.HighGrassEdge.Reach));
            var meadow = new Meadow(first, past, margin, ViewOf(map, first, past), HighestOf(high), AsideOf(low, high), edge, low, ReferenceEquals(high, low) ? null : high);
            FillCells(meadow, map, block, number);
            return meadow;
        }

        private void FillCells(Meadow meadow, LocationMap map, BoundsInt block, int number)
        {
            var around = new BoundsInt(meadow.Start.x, meadow.Start.y, 0, meadow.Size.x, meadow.Size.y, 1);
            Grow(ref _ground, meadow.Cells.Length);
            Grow(ref _walls, meadow.Cells.Length);
            map.Ground.GetTilesBlockNonAlloc(around, _ground);
            map.Walls.GetTilesBlockNonAlloc(around, _walls);
            for (int i = 0; i < meadow.Cells.Length; i++)
            {
                var cell = CellAt(around, i);
                if (_walls[i] != null)
                {
                    meadow.Cells[i].Kind = MeadowCellKind.Blocked;
                }
                else if (NumberAt(block, cell) == number)
                {
                    meadow.Cells[i].Kind = ReferenceEquals(map.Decor.GetTile(cell), meadow.High) ? MeadowCellKind.High : MeadowCellKind.Low;
                    // A mesh's colors reach the shader as they are; a tilemap's are made linear on the way.
                    meadow.Cells[i].Tint = map.Decor.GetColor(cell).linear;
                }
                else
                {
                    // Barred too where another meadow stands: all clumps are on one grid, so the two would draw the same places twice.
                    meadow.Cells[i].Kind = NumberAt(block, cell) == 0 && MayFrayOnto(_ground[i]) ? MeadowCellKind.Open : MeadowCellKind.Barred;
                }
            }
        }

        /// <summary>Onto every grass; not onto bare ground (a road, dirt, a floor), nor off the map.</summary>
        private bool MayFrayOnto(TileBase? ground)
        {
            return ground is MapTile { IsBare: false };
        }

        /// <summary>The number of the meadow a cell is in; 0 for none.</summary>
        private int NumberAt(BoundsInt block, Vector3Int cell)
        {
            return block.Contains(cell) ? _numbers[(cell.y - block.yMin) * block.size.x + cell.x - block.xMin] : 0;
        }

        private float HighestOf(MapTile tile)
        {
            float highest = 0f;
            foreach (var clump in tile.Clumps)
            {
                highest = math.max(highest, clump.rect.height);
            }

            return highest * _config.GrassBesideHigh / _config.ArtPixelsPerUnit;
        }

        /// <summary>How far aside a clump of one of two kinds may be drawn, with the spare pixels of its quad.</summary>
        private float AsideOf(MapTile low, MapTile high)
        {
            float lean = math.max(_config.GrassLean * MostBend, _config.GrassPressLean) * HighestOf(high);
            return (math.max(WidestOf(low), WidestOf(high)) * 0.5f + FillStrips.Spare) / _config.ArtPixelsPerUnit + lean;
        }

        private float WidestOf(MapTile tile)
        {
            float widest = 0f;
            foreach (var clump in tile.Clumps)
            {
                widest = math.max(widest, clump.rect.width);
            }

            return widest;
        }

        private float HeightOf(MapTile tile)
        {
            return tile.Clumps[0].rect.height;
        }

        /// <summary>
        /// What cells cover in the view root's space. The cells the edge may fray into leave room for the blades: a clump of the
        /// last row reaches no higher than they do.
        /// </summary>
        private Rect ViewOf(LocationMap map, int2 first, int2 end)
        {
            var toView = _scene.ViewRoot.worldToLocalMatrix * map.transform.localToWorldMatrix;
            var aside = new float2(PlaceClumps.CellAside, PlaceClumps.CellAbove) / _config.ArtPixelsPerUnit;
            Vector2 low = toView.MultiplyPoint3x4(new Vector3((first.x - end.y) * aside.x, (first.x + first.y) * aside.y, 0f));
            Vector2 high = toView.MultiplyPoint3x4(new Vector3((end.x - first.y) * aside.x, (end.x + end.y) * aside.y, 0f));
            return Rect.MinMaxRect(low.x, low.y, high.x, high.y);
        }

        private Vector3Int CellAt(BoundsInt block, int index)
        {
            return new Vector3Int(block.xMin + index % block.size.x, block.yMin + index / block.size.x, 0);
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
