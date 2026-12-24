using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Map;
using Unity.Cinemachine;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// Paints meadows of a test's own onto a drawn map: rounded patches, never on a blocked cell. Makes the strips that draw them too.
    /// </summary>
    public sealed class MeadowPainter
    {
        /// <summary>A tile of a painted map's decor by its name.</summary>
        public MapTile FindTile(LocationMap painted, string name)
        {
            var used = new TileBase[painted.Decor.GetUsedTilesCount()];
            painted.Decor.GetUsedTilesNonAlloc(used);
            var tile = used.FirstOrDefault(found => found.name == name) as MapTile;
            Assert.That(tile, Is.Not.Null, $"{name} on {painted.name}");
            return tile!;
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
            // Its lens is the zoom; switched off, or the game's camera would follow it.
            scene.FollowCamera = new GameObject("FollowCamera").AddComponent<CinemachineCamera>();
            scene.FollowCamera.enabled = false;
            scene.FollowCamera.transform.SetParent(scene.transform, false);
            scene.FollowCamera.Lens.OrthographicSize = zoom;
            return scene;
        }

        /// <summary>Strips of their own, for a map the game doesn't draw or one whose meadows are painted by a test.</summary>
        public MeadowStrips CreateStrips(PresentationConfig config, PresentationScene scene, Wind wind)
        {
            return new MeadowStrips(config, scene, wind, new MeadowFinder(config, scene), new ViewDestroyer());
        }

        /// <summary>An oval patch of a tile on the cells of the drawn map where nothing blocks; returns how many.</summary>
        /// <param name="painted">The same map as it is painted: the drawn one has lost its waters.</param>
        public int PaintPatch(LocationMap map, LocationMap painted, TileBase tile, int2 middle, int2 half)
        {
            int cells = 0;
            for (int y = -half.y; y <= half.y; y++)
            {
                for (int x = -half.x; x <= half.x; x++)
                {
                    var cell = new Vector3Int(middle.x + x, middle.y + y, 0);
                    if (math.length(new float2(x, y) / ((float2)half + 0.5f)) < 1f && painted.Ground.GetTile(cell) is MapTile { Water: WaterDepth.None } && !map.Walls.HasTile(cell))
                    {
                        cells++;
                        map.Decor.SetTile(cell, tile);
                    }
                }
            }

            return cells;
        }
    }
}
