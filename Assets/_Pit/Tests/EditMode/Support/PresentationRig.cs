using System;
using System.Collections.Generic;
using Pit.Presentation;
using UnityEngine;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace Pit.Tests.Support
{
    /// <summary>
    /// The presentation scene built in code (an isometric grid with cell size (1, 0.5, 1), floor and wall tilemaps, a
    /// view root, a camera target and an orthographic camera) and a config with generated 4×4 sprites and tiles.
    /// </summary>
    public sealed class PresentationRig : IDisposable
    {
        private readonly List<Object> _created = new List<Object>();

        public PresentationRig()
        {
            var grid = CreateObject("Grid").AddComponent<Grid>();
            grid.cellLayout = GridLayout.CellLayout.Isometric;
            grid.cellSize = new Vector3(1f, 0.5f, 1f);

            Scene = CreateObject("Presentation").AddComponent<PresentationScene>();
            Scene.Grid = grid;
            Scene.FloorTilemap = CreateObject("Floor", grid.transform).AddComponent<Tilemap>();
            Scene.WallTilemap = CreateObject("Walls", grid.transform).AddComponent<Tilemap>();
            Scene.ViewRoot = CreateObject("Views").transform;
            Scene.CameraTarget = CreateObject("CameraTarget").transform;
            Scene.Camera = CreateObject("Camera").AddComponent<Camera>();
            Scene.Camera.orthographic = true;

            Config = Track(ScriptableObject.CreateInstance<PresentationConfig>());
            Config.FloorTile = CreateTile(Color.green);
            Config.WallTile = CreateTile(Color.gray);
        }

        public PresentationScene Scene { get; }

        public PresentationConfig Config { get; }

        /// <summary>A tile with a generated sprite of one color, destroyed with the rig.</summary>
        public Tile CreateTile(Color color)
        {
            var texture = Track(new Texture2D(4, 4));
            var pixels = new Color[16];
            Array.Fill(pixels, color);
            texture.SetPixels(pixels);
            texture.Apply();
            var tile = Track(ScriptableObject.CreateInstance<Tile>());
            tile.sprite = Track(Sprite.Create(texture, new Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 0.5f), 4f));
            return tile;
        }

        public void Dispose()
        {
            // Children go with their parents; destroying them again would touch destroyed objects.
            for (int i = _created.Count - 1; i >= 0; i--)
            {
                if (_created[i] != null)
                {
                    Object.DestroyImmediate(_created[i]);
                }
            }

            _created.Clear();
        }

        private GameObject CreateObject(string name, Transform? parent = null)
        {
            var gameObject = Track(new GameObject(name));
            gameObject.transform.SetParent(parent, false);
            return gameObject;
        }

        private T Track<T>(T created) where T : Object
        {
            _created.Add(created);
            return created;
        }
    }
}
