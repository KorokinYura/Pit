using System;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation.Follow;
using Pit.Presentation.Input;
using Pit.Presentation.Map;
using Pit.Presentation.Village;
using Pit.Sim.Content;
using Unity.Entities;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pit.Tests.Support
{
    /// <summary>
    /// The hub view of the shipped village (the test content's hub has the shipped hub's key, so its painted map is drawn)
    /// with the presentation of the hub view built on it in the loop's order: the watched location, the map and its props,
    /// the hovered building lit, the unit views, the selection and the camera; the player's orders with a pointer that is
    /// over the UI while <see cref="Ui"/> says so, and the building openers. Nothing is observed after the first tick, so the
    /// hub view is watched. Dispose it before nothing else: it owns its world and rig.
    /// </summary>
    public sealed class VillageStage : IDisposable
    {
        private float _now = 100f;

        public VillageStage()
        {
            Sim = new SimTestWorld(decisions: false);
            try
            {
                Rig = new PresentationRig();
                Frame = new PresentationFrame(Sim, Rig);
                Selection = new Selection(Sim.World, Frame.Watched);
                Camera = new CameraRig(Rig.Scene, Rig.Config, Selection, Frame.Units, Frame.Watched, Frame.Projection);
                Pointer = new HubPointer(Rig.Scene, Frame.Watched, Frame.Props);
                var worldPointer = new WorldPointer(Rig.Scene, Frame.Projection, Frame.Watched, Frame.Units);
                Commands = new RecordingCommandSender();
                var characterOrders = new CharacterOrders(Sim.World, Commands, Frame.Watched);
                Orders = new PlayerOrders(worldPointer, Pointer, Ui, Selection, characterOrders, Camera, Openers, Hovered);
                Hover = new BuildingHover(Frame.Map, Frame.Props, Hovered, Rig.Destroyer);
                // Looking at the village's square, so its buildings are on the screen.
                Rig.Scene.Camera.transform.position = new Vector3(0f, 16f, -10f);
                Rig.Scene.Camera.orthographicSize = 12f;
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public SimTestWorld Sim { get; }

        public PresentationRig Rig { get; } = null!;

        public PresentationFrame Frame { get; } = null!;

        public WatchedLocation Watched => Frame.Watched;

        public Selection Selection { get; } = null!;

        public CameraRig Camera { get; } = null!;

        public HubPointer Pointer { get; } = null!;

        public RecordingCommandSender Commands { get; } = null!;

        public TestPointerOverUi Ui { get; } = new TestPointerOverUi();

        public BuildingOpeners Openers { get; } = new BuildingOpeners();

        public HoveredBuilding Hovered { get; } = new HoveredBuilding();

        public PlayerOrders Orders { get; } = null!;

        public BuildingHover Hover { get; } = null!;

        /// <summary>The drawn map's Walls; fails when no map is drawn.</summary>
        public Tilemap Walls
        {
            get
            {
                Assert.That(Frame.Map.Instance != null, Is.True, "a map is drawn");
                return Frame.Map.Instance!.Walls;
            }
        }

        /// <summary>The shipped hub's painted map (the prefab, never changed by play).</summary>
        public LocationMap HubPrefab
        {
            get
            {
                Assert.That(Rig.Assets.TryGetLocation(new ContentId("hub"), out var hub), Is.True, "the shipped hub");
                return hub!.Map!;
            }
        }

        /// <summary>The first tick (nothing observed: the hub view) and its frame.</summary>
        public void ShowHub()
        {
            Sim.Tick();
            Draw();
            Assert.That(Watched.IsHub, Is.True, "precondition: the hub view");
        }

        /// <summary>One frame of the presentation loop's order.</summary>
        public void Draw()
        {
            _now += 1f;
            Frame.Observe(_now);
            Hover.Sync();
            Frame.Sync(_now);
            Selection.Sync();
            Camera.Sync();
        }

        /// <summary>
        /// A screen point on the hub's building of this kind (None: a plain house): the middle of its front corner's strip, which
        /// no other building's strip covers (the wide end strips of the tavern and the storehouse reach over the back corners of
        /// the shop and the forge beside them).
        /// </summary>
        public Vector2 PointOn(BuildingKind building)
        {
            return OnScreen(CellOf(tile => tile.Building == building && tile.sprite != null && (building != BuildingKind.None || tile.name.StartsWith("house"))));
        }

        /// <summary>A screen point on the middle of the hub's Walls object with this tile name (such as the well).</summary>
        public Vector2 PointOnObject(string tileName)
        {
            return OnScreen(CellOf(tile => tile.name == tileName));
        }

        /// <summary>The cells of the hub's strips of a building of this kind, as painted.</summary>
        public Vector3Int[] StripCells(BuildingKind building)
        {
            var cells = new System.Collections.Generic.List<Vector3Int>();
            var walls = HubPrefab.Walls;
            foreach (var cell in walls.cellBounds.allPositionsWithin)
            {
                // Unity's null check: a block's missing sprite is no strip.
                if (walls.GetTile(cell) is MapTile tile && tile.sprite != null && tile.Building == building)
                {
                    cells.Add(cell);
                }
            }

            return cells.ToArray();
        }

        public void Dispose()
        {
            Hover?.Dispose();
            Frame?.Dispose();
            Rig?.Dispose();
            Sim.Dispose();
        }

        /// <summary>The front-most (lowest x + y) cell of the hub's Walls holding a matching tile.</summary>
        private Vector3Int CellOf(Func<MapTile, bool> isMatch)
        {
            var walls = HubPrefab.Walls;
            var found = new Vector3Int(int.MaxValue / 4, int.MaxValue / 4, 0);
            foreach (var cell in walls.cellBounds.allPositionsWithin)
            {
                if (walls.GetTile(cell) is MapTile tile && isMatch(tile) && cell.x + cell.y < found.x + found.y)
                {
                    found = cell;
                }
            }

            Assert.That(found.x, Is.LessThan(int.MaxValue / 4), "a matching tile on the hub's Walls");
            return found;
        }

        /// <summary>The middle of the painted sprite standing on the cell (its pivot is the cell's center).</summary>
        private Vector2 OnScreen(Vector3Int cell)
        {
            var sprite = HubPrefab.Walls.GetSprite(cell);
            var world = Walls.GetCellCenterWorld(cell) + sprite.bounds.center;
            return Rig.Scene.Camera.WorldToScreenPoint(world);
        }
    }
}
