using System;
using System.Collections.Generic;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Map;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// A meadow larger than any of the field's, with a waist-high patch, twice on the map the game draws, on the left and on the right of a
    /// cell, in strips of their own: at MaxZoom on a 16:9 screen more grass than the field shows anywhere. They take the map's decor
    /// there; <see cref="Dispose"/> gives everything back. The map's own meadows stay, and are shown and hidden with them.
    /// </summary>
    public sealed class PlantedMeadows : IDisposable
    {
        private readonly int2 _half = new int2(12, 11);
        // Straight along the screen, a gap of some cells between the two.
        private readonly int2[] _middles = { new int2(-10, 10), new int2(10, -10) };
        private readonly LocationMap _map;
        private readonly DrawnMeadows _own;
        private readonly MeadowStrips _strips;
        // Null only while they are made.
        private readonly DrawnMeadows? _planted;
        private readonly List<(Vector3Int Cell, TileBase Ground, TileChangeData Decor)> _before = new List<(Vector3Int, TileBase, TileChangeData)>();

        public PlantedMeadows(LocationMap map, LocationMap painted, int2 middle, PresentationConfig config, PresentationScene scene, Wind wind)
        {
            _map = map;
            _own = new DrawnMeadows(map);
            foreach (var aside in _middles)
            {
                Keep(middle + aside);
            }

            var painter = new MeadowPainter();
            _strips = painter.CreateStrips(config, scene, wind);
            try
            {
                var low = painter.FindTile(painted, "meadow_grass_tile");
                var high = painter.FindTile(painted, "meadow_grass_high_tile");
                foreach (var aside in _middles)
                {
                    CellCount += painter.PaintPatch(map, low, middle + aside, _half);
                    painter.PaintPatch(map, high, middle + aside, new int2(4, 3));
                }

                _strips.Draw(map);
                _strips.Sync();
                _planted = new DrawnMeadows(map, _own);
                Assert.That(_planted.Roots, Has.Count.EqualTo(1), "these meadows hang beside the map's own");
                Assert.That(_planted.Roots[0].GetComponentsInChildren<MeshRenderer>(), Is.Not.Empty, "the meadows are built and shown");
            }
            catch
            {
                // Whoever makes it gets nothing to dispose.
                Dispose();
                throw;
            }
        }

        public int CellCount { get; }

        /// <summary>
        /// All the grass on or off, the map's own too; both band heights of these are on the map once <see cref="Sync"/> has run for
        /// each zoom.
        /// </summary>
        public void Show(bool isShown)
        {
            _own.Show(isShown);
            _planted!.Show(isShown);
        }

        /// <summary>The strips of the camera's zoom, as the game's own meadows get them every frame.</summary>
        public void Sync()
        {
            _strips.Sync();
        }

        /// <summary>How many of its strips a camera shows, by their bounds.</summary>
        public int CountStripsSeen(Camera camera)
        {
            return _planted!.CountStripsSeen(camera);
        }

        /// <summary>How many strips of the map's own meadows a camera shows.</summary>
        public int CountOwnStripsSeen(Camera camera)
        {
            return _own.CountStripsSeen(camera);
        }

        public void Dispose()
        {
            _strips.Clear();
            foreach (var root in _planted?.Roots ?? Array.Empty<GameObject>())
            {
                Object.Destroy(root);
            }

            _own.Show(true);
            foreach (var (cell, ground, decor) in _before)
            {
                _map.Ground.SetTile(cell, ground);
                _map.Decor.SetTile(decor, true);
            }
        }

        /// <summary>Remembers what lies where one of the meadows comes.</summary>
        private void Keep(int2 middle)
        {
            for (int y = -_half.y; y <= _half.y; y++)
            {
                for (int x = -_half.x; x <= _half.x; x++)
                {
                    var cell = new Vector3Int(middle.x + x, middle.y + y, 0);
                    var decor = new TileChangeData(cell, _map.Decor.GetTile(cell), _map.Decor.GetColor(cell), _map.Decor.GetTransformMatrix(cell));
                    _before.Add((cell, _map.Ground.GetTile(cell), decor));
                }
            }
        }
    }
}
