using System;
using System.Collections.Generic;
using System.Linq;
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
    /// The field's largest meadow, with its waist-high patch, twice on the map the game draws, on the left and on the right of a
    /// cell, in strips of their own: as many strips on one screen as a player gets to see. They take the map's decor there;
    /// <see cref="Dispose"/> gives everything back.
    /// </summary>
    public sealed class PlantedMeadows : IDisposable
    {
        private readonly int2 _half = new int2(12, 11);
        // Straight along the screen, a gap of some cells between the two.
        private readonly int2[] _middles = { new int2(-10, 10), new int2(10, -10) };
        private readonly LocationMap _map;
        private readonly MeadowStrips _strips;
        // Null only while it is made.
        private readonly GameObject? _root;
        private readonly List<(Vector3Int Cell, TileBase Ground, TileChangeData Decor)> _before = new List<(Vector3Int, TileBase, TileChangeData)>();

        public PlantedMeadows(LocationMap map, int2 middle, PresentationConfig config, PresentationScene scene, Wind wind)
        {
            _map = map;
            foreach (var aside in _middles)
            {
                Keep(middle + aside);
            }

            var painter = new MeadowPainter();
            _strips = painter.CreateStrips(config, scene, wind);
            try
            {
                foreach (var aside in _middles)
                {
                    CellCount += painter.PaintPatch(map, "meadow_grass_tile", middle + aside, _half).Count;
                    painter.PaintPatch(map, "meadow_grass_high_tile", middle + aside, new int2(4, 3));
                }

                _strips.Draw(map);
                _strips.Sync();
                var roots = map.GetComponentsInChildren<Transform>(true).Where(child => child.name == "Meadows").ToList();
                _root = roots.Count > 0 ? roots[^1].gameObject : null;
                Assert.That(roots, Has.Count.EqualTo(1), "only these meadows are on the map");
                Assert.That(_root!.GetComponentsInChildren<MeshRenderer>(), Is.Not.Empty, "the meadows are built and shown");
            }
            catch
            {
                // Whoever makes it gets nothing to dispose.
                Dispose();
                throw;
            }
        }

        public int CellCount { get; }

        /// <summary>Its strips on or off; both band heights are on the map once <see cref="Sync"/> has run for each zoom.</summary>
        public void Show(bool isShown)
        {
            _root!.SetActive(isShown);
        }

        /// <summary>The strips of the camera's zoom, as the game's own meadows get them every frame.</summary>
        public void Sync()
        {
            _strips.Sync();
        }

        /// <summary>How many of its strips a camera shows, by their bounds.</summary>
        public int CountStripsSeen(Camera camera)
        {
            var planes = GeometryUtility.CalculateFrustumPlanes(camera);
            return _root!.GetComponentsInChildren<MeshRenderer>().Count(strip => GeometryUtility.TestPlanesAABB(planes, strip.bounds));
        }

        public void Dispose()
        {
            _strips.Clear();
            Object.Destroy(_root);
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
