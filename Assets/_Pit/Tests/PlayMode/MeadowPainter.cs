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
        private const float CameraDistance = 10f;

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
            scene.Camera = camera;
            scene.ViewRoot = new GameObject("Views").transform;
            scene.ViewRoot.SetParent(scene.transform, false);
            scene.CameraTarget = new GameObject("Target").transform;
            scene.CameraTarget.SetParent(scene.transform, false);
            // Never switched on: the game's own camera would go where this one is.
            var follow = new GameObject("FollowCamera");
            follow.SetActive(false);
            follow.transform.SetParent(scene.transform, false);
            scene.FollowCamera = follow.AddComponent<CinemachineCamera>();
            scene.FollowCamera.Follow = scene.CameraTarget;
            LookAt(scene, Vector3.zero, zoom);
            return scene;
        }

        /// <summary>The camera of such a scene over a place at a zoom, the follow camera and its target with it, as after a frame of the game.</summary>
        public void LookAt(PresentationScene scene, Vector3 place, float zoom)
        {
            scene.CameraTarget.position = place;
            scene.Camera.transform.position = place + CameraDistance * Vector3.back;
            scene.FollowCamera.ForceCameraPosition(scene.Camera.transform.position, Quaternion.identity);
            SetZoom(scene, zoom);
        }

        /// <summary>The camera of such a scene stays where it is, at another zoom.</summary>
        public void SetZoom(PresentationScene scene, float zoom)
        {
            scene.Camera.orthographicSize = zoom;
            scene.FollowCamera.Lens.OrthographicSize = zoom;
        }

        /// <summary>Strips of their own, for a map the game doesn't draw or one whose meadows are painted by a test.</summary>
        public MeadowStrips CreateStrips(PresentationConfig config, PresentationScene scene, Wind wind)
        {
            return new MeadowStrips(config, scene, wind, new MeadowFinder(config, scene), new ViewDestroyer());
        }

        /// <summary>An oval patch of a tile on the cells of the map where nothing blocks; returns how many.</summary>
        public int PaintPatch(LocationMap map, TileBase tile, int2 middle, int2 half)
        {
            int cells = 0;
            for (int y = -half.y; y <= half.y; y++)
            {
                for (int x = -half.x; x <= half.x; x++)
                {
                    var cell = new Vector3Int(middle.x + x, middle.y + y, 0);
                    if (math.length(new float2(x, y) / ((float2)half + 0.5f)) < 1f && map.Ground.HasTile(cell) && !map.Walls.HasTile(cell))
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
