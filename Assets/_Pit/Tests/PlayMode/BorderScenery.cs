using System.Collections.Generic;
using NUnit.Framework;
using Pit.ContentAssets;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// The tiles of a drawn map and of the scenery past it, counted over a screen's cells: the Walls and Decor of the map's own
    /// cells, and past them the edge's props (on the drawn Walls too) and its ground. Reads the drawn tilemaps, so a repaint
    /// moves what it finds. Walls, Decor and the edge's props are drawn one sprite at a time; the ground is not, so it is
    /// counted but doesn't choose the screen.
    /// </summary>
    public sealed class BorderScenery
    {
        private readonly LocationMap _map;
        private readonly MapOutline _outline;
        private readonly int2 _size;

        public BorderScenery(LocationMap map, MapOutline outline, int2 size)
        {
            _map = map;
            _outline = outline;
            _size = size;
        }

        /// <summary>
        /// The map's cell along its outline whose screen (<paramref name="offsets"/> from its middle cell) shows the most
        /// Walls, Decor and edge props; the first by row of equals. The camera's middle may stand on any of them.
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

            var fullest = new int2(-1);
            int most = -1;
            for (int y = 0; y < _size.y; y++)
            {
                for (int x = 0; x < _size.x; x++)
                {
                    var cell = new int2(x, y);
                    float distance = _outline.Distance((float2)cell + 0.5f);
                    if (distance > 0f || distance <= -1f)
                    {
                        continue;
                    }

                    int count = 0;
                    foreach (var offset in offsets)
                    {
                        var shown = cell + offset - first;
                        count += sprites[shown.x, shown.y];
                    }

                    if (count > most)
                    {
                        most = count;
                        fullest = cell;
                    }
                }
            }

            Assert.That(most, Is.GreaterThan(0), "a cell of the map along its outline, with scenery on its screen");
            return fullest;
        }

        /// <summary>What the screen over a cell shows.</summary>
        public Count CountOver(int2 middle, IReadOnlyList<int2> offsets)
        {
            var count = new Count();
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
            public int Decor;
            /// <summary>The trees and bushes past the map.</summary>
            public int EdgeProps;
            public int EdgeGround;

            public override string ToString()
            {
                return $"{Walls} wall and {Decor} decor tiles, {EdgeProps} props and {EdgeGround} ground tiles past the map";
            }
        }
    }
}
