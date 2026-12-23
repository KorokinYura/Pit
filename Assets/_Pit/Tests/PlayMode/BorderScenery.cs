using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// The tiles of a drawn map and of the scenery past it, counted over a screen's cells: the Walls and Decor of the map's own
    /// cells, and past them the edge's props (on the drawn Walls too) and its ground. Reads the drawn tilemaps, so a repaint
    /// moves what it finds. Walls, Decor and the edge's props are drawn one sprite at a time; the ground and the short tufts of
    /// grass (<see cref="PaintedTufts"/>) are not, so they are counted but don't choose the screen.
    /// </summary>
    public sealed class BorderScenery
    {
        // The search looks at every so many cells first, then at each cell around the best of those.
        private const int CoarseStep = 4;
        // The fewest sprites the fullest screen shows; the field's has about 1180 at 4:3 and 1380 at 16:9.
        private const int FewestSprites = 1000;

        private readonly LocationMap _map;
        private readonly MapOutline _outline;
        private readonly int2 _size;
        private readonly PaintedTufts _tufts;

        public BorderScenery(LocationMap map, MapOutline outline, int2 size, PaintedTufts tufts)
        {
            _map = map;
            _outline = outline;
            _size = size;
            _tufts = tufts;
        }

        /// <summary>
        /// The cell whose screen (<paramref name="offsets"/> from its middle cell) shows the most Walls, Decor and edge props,
        /// of all the camera's middle may stand on (those within the map's outline): of every <see cref="CoarseStep"/>th cell
        /// first, then of the cells around the best; the first by row of equals. Fails when even that screen is too empty.
        /// </summary>
        public int2 FullestCell(IReadOnlyList<int2> offsets)
        {
            // Every tile once, since the screens of the cells side by side overlap.
            var low = new int2(int.MaxValue);
            var high = new int2(int.MinValue);
            foreach (var offset in offsets)
            {
                low = math.min(low, offset);
                high = math.max(high, offset);
            }

            var first = math.min(low, 0);
            var span = _size + math.max(high, 0) - first;
            var sprites = new int[span.x, span.y];
            for (int y = 0; y < span.y; y++)
            {
                for (int x = 0; x < span.x; x++)
                {
                    var cell = new Vector3Int(x + first.x, y + first.y, 0);
                    sprites[x, y] = (_map.Walls.HasTile(cell) ? 1 : 0) + (_map.Decor.HasTile(cell) ? 1 : 0);
                }
            }

            var coarse = Fullest(int2.zero, _size - 1, CoarseStep, out _);
            var nearStart = math.max(coarse - CoarseStep, 0);
            var nearEnd = math.min(coarse + CoarseStep, _size - 1);
            var fullest = Fullest(nearStart, nearEnd, 1, out int most);
            Assert.That(most, Is.GreaterThanOrEqualTo(FewestSprites), $"wall, decor and edge sprites on the fullest screen, over {fullest}");
            return fullest;

            int2 Fullest(int2 start, int2 end, int step, out int mostSprites)
            {
                var best = int2.zero;
                mostSprites = -1;
                for (int y = start.y; y <= end.y; y += step)
                {
                    for (int x = start.x; x <= end.x; x += step)
                    {
                        var cell = new int2(x, y);
                        if (_outline.Distance((float2)cell + 0.5f) > 0f)
                        {
                            continue;
                        }

                        int count = 0;
                        foreach (var offset in offsets)
                        {
                            var shown = cell + offset - first;
                            count += sprites[shown.x, shown.y];
                        }

                        if (count > mostSprites)
                        {
                            mostSprites = count;
                            best = cell;
                        }
                    }
                }

                return best;
            }
        }

        /// <summary>What the screen over a cell shows.</summary>
        public Count CountOver(int2 middle, IReadOnlyList<int2> offsets)
        {
            var count = new Count { Tufts = _tufts.CountOn(offsets.Select(offset => middle + offset)) };
            foreach (var offset in offsets)
            {
                var cell = middle + offset;
                var tile = new Vector3Int(cell.x, cell.y, 0);
                bool isOnMap = math.all(cell >= 0) && math.all(cell < _size);
                int walls = _map.Walls.HasTile(tile) ? 1 : 0;
                count.Walls += isOnMap ? walls : 0;
                count.EdgeProps += isOnMap ? 0 : walls;
                count.EdgeGround += !isOnMap && _map.Ground.HasTile(tile) ? 1 : 0;
                count.Decor += _map.Decor.HasTile(tile) ? 1 : 0;
            }

            return count;
        }

        public struct Count
        {
            /// <summary>Walls tiles on the map's own cells.</summary>
            public int Walls;
            /// <summary>Without the short tufts.</summary>
            public int Decor;
            public int Tufts;
            /// <summary>The trees and bushes past the map.</summary>
            public int EdgeProps;
            public int EdgeGround;

            public override string ToString()
            {
                return $"{Walls} wall and {Decor} decor tiles and {Tufts} painted tufts, {EdgeProps} props and {EdgeGround} ground tiles past the map";
            }
        }
    }
}
