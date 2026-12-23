using System.Collections.Generic;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Map;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// Paints the meadows a map is to have onto a drawn copy of it, until the shipped maps have their own: rounded patches of
    /// knee-high grass, some with a waist-high middle, never on a blocked cell. The tiles are loaded as assets: no map has them.
    /// </summary>
    public sealed class MeadowPainter
    {
        // Middle and half size in cells, and those of its waist-high patch: the field's eight, as planned.
        private readonly (int2 Middle, int2 Half, int2 HighMiddle, int2 HighHalf)[] _field =
        {
            (new int2(35, 48), new int2(8, 7), new int2(31, 45), new int2(3, 2)),
            (new int2(51, 37), new int2(8, 6), default, default),
            (new int2(105, 102), new int2(12, 11), new int2(109, 98), new int2(4, 3)),
            (new int2(119, 128), new int2(9, 8), new int2(119, 129), new int2(3, 3)),
            (new int2(82, 60), new int2(6, 6), default, default),
            (new int2(27, 96), new int2(6, 6), default, default),
            (new int2(155, 76), new int2(10, 8), new int2(155, 76), new int2(4, 3)),
            (new int2(63, 145), new int2(9, 8), new int2(63, 145), new int2(3, 3)),
        };

        /// <summary>A meadow's tile by its name.</summary>
        public MapTile FindTile(string name)
        {
            string folder = name.StartsWith("wheat") ? "Village" : "Placeholders";
            var tile = AssetDatabase.LoadAssetAtPath<MapTile>($"Assets/_Pit/Art/{folder}/Tiles/{name}.asset");
            Assert.That(tile, Is.Not.Null, name);
            return tile;
        }

        /// <summary>A scene for strips alone, for the test to destroy: a camera that renders only on request, over the world's origin at a zoom.</summary>
        public PresentationScene CreateScene(float zoom)
        {
            var scene = new GameObject("MeadowScene").AddComponent<PresentationScene>();
            // Beside the views, not over them: it moves.
            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.transform.SetParent(scene.transform, false);
            camera.enabled = false;
            camera.orthographic = true;
            camera.orthographicSize = zoom;
            scene.Camera = camera;
            scene.ViewRoot = new GameObject("Views").transform;
            scene.ViewRoot.SetParent(scene.transform, false);
            scene.CameraTarget = new GameObject("Target").transform;
            scene.CameraTarget.SetParent(scene.transform, false);
            return scene;
        }

        /// <summary>Strips of their own, for a map the game doesn't draw or one whose meadows are painted by a test.</summary>
        public MeadowStrips CreateStrips(PresentationConfig config, PresentationScene scene, Wind wind)
        {
            return new MeadowStrips(config, scene, wind, new MeadowFinder(config, scene), new ViewDestroyer());
        }

        /// <summary>The field's eight meadows; returns each one's cells.</summary>
        public List<List<Vector3Int>> PaintField(LocationMap map)
        {
            var meadows = new List<List<Vector3Int>>();
            foreach (var (middle, half, highMiddle, highHalf) in _field)
            {
                var cells = PaintPatch(map, "meadow_grass_tile", middle, half);
                if (highHalf.x > 0)
                {
                    PaintPatch(map, "meadow_grass_high_tile", highMiddle, highHalf);
                }

                meadows.Add(cells);
            }

            return meadows;
        }

        /// <summary>An oval patch of a tile on the cells of the map where nothing blocks; returns them.</summary>
        public List<Vector3Int> PaintPatch(LocationMap map, string name, int2 middle, int2 half)
        {
            var tile = FindTile(name);
            var cells = new List<Vector3Int>();
            for (int y = -half.y; y <= half.y; y++)
            {
                for (int x = -half.x; x <= half.x; x++)
                {
                    var cell = new Vector3Int(middle.x + x, middle.y + y, 0);
                    if (math.length(new float2(x, y) / ((float2)half + 0.5f)) < 1f && map.Ground.HasTile(cell) && !map.Walls.HasTile(cell))
                    {
                        cells.Add(cell);
                        map.Decor.SetTile(cell, tile);
                    }
                }
            }

            return cells;
        }
    }
}
