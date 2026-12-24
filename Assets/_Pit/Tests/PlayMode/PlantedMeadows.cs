using System;
using System.Collections.Generic;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation.Map;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// A meadow larger than any of the field's, with a waist-high patch, twice on the map the game draws, above and on the right of a
    /// cell: at MaxZoom on a 16:9 screen more grass than the field shows anywhere. They take the map's decor there and are drawn by the
    /// game's own strips together with the map's meadows, so the game presses all of them (<see cref="GrassPress"/>). While they are
    /// hidden the game knows of no meadow and presses nothing. <see cref="Dispose"/> gives everything back.
    /// </summary>
    public sealed class PlantedMeadows : IDisposable
    {
        // More than building all that is near the screen takes, a few bands a sync.
        private const int EnoughSyncs = 1000;

        private readonly int2 _half = new int2(12, 11);
        // One up the screen and a little to the left, where the screens by the field's far pond are dry: the pond lies on their left. One on the right.
        private readonly int2[] _middles = { new int2(8, 13), new int2(10, -10) };
        private readonly LocationMap _map;
        private readonly MeadowStrips _strips;
        // The tiles of the map's own meadows as painted, and of all: drawing takes them off the map every time.
        private readonly TileChangeData[] _own;
        private readonly TileChangeData[] _all = Array.Empty<TileChangeData>();
        private readonly List<TileChangeData> _before = new List<TileChangeData>();
        private bool _isShown;

        /// <param name="strips">The game's, which have drawn the meadows of <paramref name="map"/>.</param>
        /// <param name="painted">The map as it is painted.</param>
        public PlantedMeadows(LocationMap map, LocationMap painted, int2 middle, MeadowStrips strips)
        {
            _map = map;
            _strips = strips;
            _own = MeadowTilesOf(painted);
            foreach (var aside in _middles)
            {
                Keep(middle + aside);
            }

            Hide();
            try
            {
                var painter = new MeadowPainter();
                var low = painter.FindTile(painted, "meadow_grass_tile");
                var high = painter.FindTile(painted, "meadow_grass_high_tile");
                map.Decor.SetTiles(_own, true);
                foreach (var aside in _middles)
                {
                    CellCount += painter.PaintPatch(map, painted, low, middle + aside, _half);
                    painter.PaintPatch(map, painted, high, middle + aside, new int2(4, 3));
                }

                _all = MeadowTilesOf(map);
                Show(true);
                Assert.That(new DrawnMeadows(map).Roots, Has.Count.EqualTo(1), "all meadows are drawn once");
            }
            catch
            {
                // Whoever makes it gets nothing to dispose.
                Dispose();
                throw;
            }
        }

        /// <summary>How many cells the two have.</summary>
        public int CellCount { get; }

        /// <summary>
        /// All the grass on or off, the map's own too, and with it the game's work for it. Shown again it is made anew in this
        /// call, all of it near the screen in both band heights, which takes long: the frames after it are as any others.
        /// </summary>
        public void Show(bool isShown)
        {
            if (isShown == _isShown)
            {
                return;
            }

            if (!isShown)
            {
                Hide();
                return;
            }

            Draw(_all);
            int syncs = 0;
            do
            {
                _strips.Sync(false);
                syncs++;
            }
            while (!_strips.IsSettled && syncs < EnoughSyncs);
            Assert.That(_strips.IsSettled, Is.True, "all near the screen is built");
            _isShown = true;
        }

        public void Dispose()
        {
            Hide();
            _map.Decor.SetTiles(_before.ToArray(), true);
            // The game builds what is near in its next frame.
            Draw(_own);
        }

        private void Draw(TileChangeData[] meadows)
        {
            _map.Decor.SetTiles(meadows, true);
            _strips.Draw(_map);
        }

        /// <summary>Takes the strips away, with the objects they leave, which else go with the map.</summary>
        private void Hide()
        {
            _strips.Clear();
            foreach (var root in new DrawnMeadows(_map).Roots)
            {
                // It is there until the frame ends.
                root.SetActive(false);
                root.transform.SetParent(null);
                Object.Destroy(root);
            }

            _isShown = false;
        }

        private TileChangeData[] MeadowTilesOf(LocationMap map)
        {
            var decor = map.Decor;
            var tiles = new List<TileChangeData>();
            foreach (var cell in decor.cellBounds.allPositionsWithin)
            {
                if (decor.GetTile(cell) is MapTile { Clumps: { Length: > 0 } })
                {
                    tiles.Add(ReadTile(decor, cell));
                }
            }

            return tiles.ToArray();
        }

        /// <summary>Remembers what lies where one of the meadows comes.</summary>
        private void Keep(int2 middle)
        {
            for (int y = -_half.y; y <= _half.y; y++)
            {
                for (int x = -_half.x; x <= _half.x; x++)
                {
                    _before.Add(ReadTile(_map.Decor, new Vector3Int(middle.x + x, middle.y + y, 0)));
                }
            }
        }

        private TileChangeData ReadTile(Tilemap decor, Vector3Int cell)
        {
            return new TileChangeData(cell, decor.GetTile(cell), decor.GetColor(cell), decor.GetTransformMatrix(cell));
        }
    }
}
