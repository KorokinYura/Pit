using System;
using System.Collections.Generic;
using Pit.ContentAssets;
using Pit.Presentation;
using TMPro;
using Unity.Cinemachine;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace Pit.Tests.Support
{
    /// <summary>
    /// The presentation scene built in code (an isometric grid with cell size (1, 0.5, 1), floor and wall tilemaps, a
    /// view root, a camera target, an orthographic camera (1280×720 pixels) with a CinemachineBrain and a Cinemachine camera following the target) and a config with
    /// generated 4×4 sprites and tiles, the number font, colors, sizes, the project's sorting layers, a zoom range and the input values,
    /// and the shipped content catalog.
    /// </summary>
    public sealed class PresentationRig : IDisposable
    {
        /// <summary>The project's number font, as PresentationConfig.asset uses it.</summary>
        public const string NumberFontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";

        /// <summary>The game's one content catalog, as Main.unity and the simulation subscene use it.</summary>
        public const string CatalogPath = "Assets/_Pit/Content/ContentCatalog.asset";

        private readonly List<Object> _created = new List<Object>();

        public PresentationRig()
        {
            var grid = CreateObject("Grid").AddComponent<Grid>();
            grid.cellLayout = GridLayout.CellLayout.Isometric;
            grid.cellSize = new Vector3(1f, 0.5f, 1f);

            Scene = CreateObject("Presentation").AddComponent<PresentationScene>();
            Scene.Grid = grid;
            Scene.FloorTilemap = CreateObject("Floor", grid.transform).AddComponent<Tilemap>();
            var floorRenderer = Scene.FloorTilemap.gameObject.AddComponent<TilemapRenderer>();
            floorRenderer.mode = TilemapRenderer.Mode.Chunk;
            floorRenderer.sortingLayerName = "Ground";
            Scene.WallTilemap = CreateObject("Walls", grid.transform).AddComponent<Tilemap>();
            Scene.ViewRoot = CreateObject("Views").transform;
            Scene.CameraTarget = CreateObject("CameraTarget").transform;
            Scene.Camera = CreateObject("Camera").AddComponent<Camera>();
            Scene.Camera.orthographic = true;
            // A target texture fixes the camera's pixel size, so screen points mean the same in every run (batchmode has no screen).
            Scene.Camera.targetTexture = Track(new RenderTexture(1280, 720, 0));
            // As in Main.unity: the brain applies the follow camera's lens mode, orthographic by default.
            var brain = Scene.Camera.gameObject.AddComponent<CinemachineBrain>();
            brain.LensModeOverride = new CinemachineBrain.LensModeOverrideSettings { Enabled = true, DefaultMode = LensSettings.OverrideModes.Orthographic };
            Scene.FollowCamera = CreateObject("FollowCamera").AddComponent<CinemachineCamera>();
            Scene.FollowCamera.Follow = Scene.CameraTarget;
            Scene.FollowCamera.Lens.ModeOverride = LensSettings.OverrideModes.Orthographic;

            Config = Track(ScriptableObject.CreateInstance<PresentationConfig>());
            Config.FloorTile = CreateTile(Color.green);
            Config.WallTile = CreateTile(Color.gray);
            Config.UnitSprite = CreateSprite(Color.white, new Vector2(0.5f, 0f));
            Config.CharacterColor = Color.blue;
            Config.EnemyColor = Color.red;
            Config.UnitLayer = "Units";
            Config.SnapDistance = 2f;
            Config.BarSprite = CreateSprite(Color.white, new Vector2(0f, 0.5f));
            Config.HealthBarBack = Color.black;
            Config.HealthBarFill = Color.green;
            Config.HealthBarSize = new Vector2(0.8f, 0.08f);
            Config.HealthBarOffset = 0.15f;
            Config.OverlayLayer = "Overlay";
            Config.LootSprite = CreateSprite(Color.white, new Vector2(0.5f, 0.5f));
            Config.RarityColors = new[] { Color.gray, Color.green, Color.blue, Color.magenta, new Color(1f, 0.5f, 0f) };
            Config.LootSize = 0.4f;
            Config.GroundLayer = "Ground";
            Config.LootOrder = 1;
            Config.DefaultZoom = 6f;
            Config.MinZoom = 3f;
            Config.MaxZoom = 12f;
            Config.ZoomStep = 1f;
            Config.PanSpeed = 1f;
            Config.SteerDistance = 1.5f;
            // The project's one number font (TextMeshPro's essential resources); an asset, so not destroyed with the rig.
            Config.NumberFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(NumberFontPath);
            Config.EnemyHitColor = Color.white;
            Config.EnemyCritColor = new Color(1f, 0.6f, 0f);
            Config.CharacterHitColor = Color.red;
            Config.HealColor = Color.green;
            Config.NumberSize = 0.4f;
            Config.NumberStartHeight = 0.5f;
            Config.CritNumberScale = 1.5f;
            Config.NumberRise = 0.6f;
            Config.NumberSeconds = 1f;
            // The shipped catalog; an asset, so not destroyed with the rig.
            Catalog = AssetDatabase.LoadAssetAtPath<ContentCatalog>(CatalogPath);
        }

        public PresentationScene Scene { get; }

        public PresentationConfig Config { get; }

        public ContentCatalog Catalog { get; }

        /// <summary>The screen point (camera pixels) that shows a point of the view root's space.</summary>
        public Vector2 ToScreen(Vector3 viewPosition)
        {
            return Scene.Camera.WorldToScreenPoint(Scene.ViewRoot.TransformPoint(viewPosition));
        }

        /// <summary>A tile with a generated sprite of one color, destroyed with the rig.</summary>
        public Tile CreateTile(Color color)
        {
            var tile = Track(ScriptableObject.CreateInstance<Tile>());
            tile.sprite = CreateSprite(color, new Vector2(0.5f, 0.5f));
            return tile;
        }

        /// <summary>A 4×4 sprite of one color, one unit wide, with a normalized pivot; destroyed with the rig.</summary>
        public Sprite CreateSprite(Color color, Vector2 pivot)
        {
            var texture = Track(new Texture2D(4, 4));
            var pixels = new Color[16];
            Array.Fill(pixels, color);
            texture.SetPixels(pixels);
            texture.Apply();
            return Track(Sprite.Create(texture, new Rect(0f, 0f, 4f, 4f), pivot, 4f));
        }

        public void Dispose()
        {
            // A camera still rendering into its texture logs an error when the texture goes first.
            if (Scene.Camera != null)
            {
                Scene.Camera.targetTexture = null;
            }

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
