using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pit.App;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Map;
using Pit.Presentation.Settings;
using Pit.Sim.Content;
using Pit.Sim.Locations;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.Tilemaps;
using VContainer;
using VContainer.Unity;

namespace Pit.Tests.Presentation
{
    /// <summary>
    /// The map view draws the watched location's painted map prefab from the shipped catalog (the test content's
    /// field and cellar share their keys with the shipped locations).
    /// </summary>
    public sealed class MapViewTests
    {
        private SimTestWorld _sim = null!;
        private PresentationRig _rig = null!;
        private WatchedLocation _watched = null!;
        private MapView _map = null!;

        [SetUp]
        public void CreateWorld()
        {
            _sim = new SimTestWorld();
            _rig = new PresentationRig();
            _watched = new WatchedLocation(_sim.World);
            _map = new MapView(_sim.World, _watched, _rig.Scene, _rig.Assets, _rig.Destroyer, new GroundBlend(_rig.Destroyer));
        }

        [TearDown]
        public void DisposeWorld()
        {
            _map.Dispose();
            _rig.Dispose();
            _sim.Dispose();
        }

        [Test]
        public void BeforeFirstTick_NotALocation()
        {
            Draw();

            Assert.That(_watched.IsLocation, Is.False);
            Assert.That(_watched.Changed, Is.False);
            AssertNoMap();
        }

        [Test]
        public void HubView_NoMap()
        {
            _sim.Tick();

            Draw();

            Assert.That(_watched.IsLocation, Is.False);
            Assert.That(_watched.Group, Is.EqualTo(Entity.Null));
            AssertNoMap();
        }

        [Test]
        public void WatchedGroupInHub_NoMap()
        {
            var group = _sim.CreateGroup(_sim.Hire("a", "warrior"));
            _sim.Observe(group);

            Draw();

            Assert.That(_watched.Group, Is.EqualTo(group));
            Assert.That(_watched.IsLocation, Is.False);
            AssertNoMap();
        }

        [Test]
        public void WatchedLocation_DrawsItsMapPrefab()
        {
            var group = SendAndWatch("a", "field");

            Draw();

            var field = _sim.EntityManager.GetComponentData<Location>(_sim.GetLocation("field"));
            Assert.That(_watched.Changed, Is.True);
            Assert.That(_watched.IsLocation, Is.True);
            Assert.That(_watched.Group, Is.EqualTo(group));
            Assert.That(_watched.Index, Is.EqualTo(field.Index));
            Assert.That(_watched.ContentIndex, Is.EqualTo(field.ContentIndex));
            AssertDrawn("field");
        }

        [Test]
        public void DrawnMap_CellsLineUpWithProjection()
        {
            SendAndWatch("a", "field");

            Draw();

            // A tile's center on screen is where a unit standing in the middle of that tile is drawn.
            var projection = new IsoProjection(_rig.Scene);
            foreach (var cell in new[] { new int2(0, 0), new int2(3, 2), new int2(17, 9) })
            {
                var tileCenter = _map.Instance!.Ground.GetCellCenterWorld(new Vector3Int(cell.x, cell.y, 0));
                var unitCenter = _rig.Scene.ViewRoot.TransformPoint(projection.ToView(cell + new float2(0.5f, 0.5f)));
                Assert.That(Vector3.Distance(tileCenter, unitCenter), Is.LessThan(1e-4f), $"cell {cell}: {tileCenter} vs {unitCenter}");
            }
        }

        [Test]
        public void DrawnMap_ZonesHidden()
        {
            SendAndWatch("a", "field");

            Draw();

            // Zones are painted for the bake and shown while painting the prefab, never drawn in play.
            var drawn = _map.Instance!.Zones.GetComponent<TilemapRenderer>();
            Assert.That(drawn, Is.Not.Null);
            Assert.That(drawn.enabled, Is.False);
            Assert.That(Asset("field").Map!.Zones.GetComponent<TilemapRenderer>().enabled, Is.True, "the prefab is left as painted");
            Assert.That(_map.Instance.Ground.GetComponent<TilemapRenderer>().enabled, Is.True, "the other layers are drawn");
        }

        [Test]
        public void DrawnMap_RoadAndDirtBlend_PrefabUntouched()
        {
            SendAndWatch("a", "field");

            Draw();

            var prefab = Asset("field").Map!;
            var drawn = _map.Instance!;
            foreach (var name in new[] { "road_tile", "dirt_tile" })
            {
                var tile = (MapTile)FindTile(prefab.Ground, name, out var cell);
                Assert.That(drawn.Ground.GetTile(cell), Is.SameAs(tile.Under), $"{name} at {cell}: its Under is drawn under the blend");
                Assert.That(prefab.Ground.GetTile(cell), Is.SameAs(tile), $"{name} at {cell}: the prefab is left as painted");
                var layer = drawn.transform.Find("Blend " + name);
                Assert.That(layer != null && layer.GetComponent<Tilemap>().GetTile(cell) != null, Is.True, $"{name} at {cell}: blended");
            }
        }

        [Test]
        public void LocationSwitch_DestroysOldMap()
        {
            SendAndWatch("a", "field");
            Draw();
            var fieldMap = _map.Instance;
            FindTile(Asset("field").Map!.Ground, "road_tile", out var roadCell);
            var blendTile = fieldMap!.transform.Find("Blend road_tile").GetComponent<Tilemap>().GetTile(roadCell);
            Assert.That(blendTile != null, Is.True);

            SendAndWatch("b", "cellar");
            Draw();

            Assert.That(_watched.Changed, Is.True);
            Assert.That(fieldMap == null, Is.True, "the field's map is destroyed");
            Assert.That(blendTile == null, Is.True, "the field's runtime blend tiles are destroyed");
            AssertDrawn("cellar");
        }

        [Test]
        public void SwitchToHub_DestroysMap()
        {
            SendAndWatch("a", "field");
            Draw();

            _sim.Observe(Entity.Null);
            Draw();

            Assert.That(_watched.Changed, Is.True);
            AssertNoMap();
        }

        [Test]
        public void WatchedGroupRecalled_DestroysMap()
        {
            var group = SendAndWatch("a", "field");
            Draw();

            _sim.Recall(group);
            Draw();

            Assert.That(_watched.IsLocation, Is.False);
            AssertNoMap();
        }

        [Test]
        public void ObservedGroupDestroyed_DestroysMap()
        {
            var group = SendAndWatch("a", "field");
            Draw();

            // ObservedGroup still names the destroyed entity: a stale reference must read as the hub view.
            _sim.EntityManager.DestroyEntity(group);
            Assert.DoesNotThrow(Draw);

            Assert.That(_watched.Changed, Is.True);
            Assert.That(_watched.IsLocation, Is.False);
            Assert.That(_watched.Group, Is.EqualTo(Entity.Null));
            AssertNoMap();
        }

        [Test]
        public void SameLocation_SameInstance()
        {
            SendAndWatch("a", "field");
            Draw();
            var drawn = _map.Instance;

            _sim.Tick();
            Draw();

            Assert.That(_watched.Changed, Is.False);
            Assert.That(_map.Instance, Is.SameAs(drawn));
            Assert.That(_rig.Scene.MapRoot.childCount, Is.EqualTo(1));
        }

        [Test]
        public void MissingContentFrame_KeepsMap()
        {
            SendAndWatch("a", "field");
            Draw();
            var drawn = _map.Instance;

            // A SubScene re-streaming its baked content: the content entity is gone for a frame.
            var content = _sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            _sim.EntityManager.DestroyEntity(content.GetSingletonEntity());
            Draw();

            Assert.That(_watched.Changed, Is.False);
            Assert.That(_map.Instance, Is.SameAs(drawn));
            Assert.That(drawn != null, Is.True, "the drawn map is kept");
        }

        [Test]
        public void LocationWithoutMapAsset_NoMapAndOneWarning()
        {
            // The test content's arena has no location asset in the shipped catalog.
            SendAndWatch("a", "arena");
            LogAssert.Expect(LogType.Warning, new Regex("arena"));

            Draw();
            _sim.Tick();
            Draw();

            Assert.That(_watched.IsLocation, Is.True);
            AssertNoMap();
            // Warned on the change only, not on the frames after it.
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Loop_RefreshesThenDraws()
        {
            var builder = new ContainerBuilder();
            new SimInstaller(_sim.World).Install(builder);
            new PresentationInstaller(_rig.Scene, _rig.Config, _rig.Catalog, new DisplaySettings()).Install(builder);
            using var container = builder.Build();
            var loops = container.Resolve<IReadOnlyList<ILateTickable>>();
            Assert.That(loops.Count, Is.EqualTo(1));
            Assert.That(loops[0], Is.TypeOf<PresentationLoop>());
            SendAndWatch("a", "field");

            loops[0].LateTick();

            var drawn = container.Resolve<MapView>().Instance;
            Assert.That(drawn, Is.Not.Null);
            AssertSameMap(drawn!, Asset("field").Map!);
        }

        private Entity SendAndWatch(string name, string locationKey)
        {
            var group = _sim.CreateGroup(_sim.Hire(name, "warrior"));
            _sim.SendGroup(group, locationKey);
            _sim.Observe(group);
            _sim.Tick();
            return group;
        }

        private void Draw()
        {
            _watched.Refresh();
            _map.Sync();
        }

        private LocationAsset Asset(string locationKey)
        {
            Assert.That(_rig.Assets.TryGetLocation(new ContentId(locationKey), out var asset), Is.True, locationKey);
            return asset!;
        }

        /// <summary>The first cell of <paramref name="tilemap"/> holding the tile named <paramref name="name"/>.</summary>
        private TileBase FindTile(Tilemap tilemap, string name, out Vector3Int cell)
        {
            foreach (var position in tilemap.cellBounds.allPositionsWithin)
            {
                var tile = tilemap.GetTile(position);
                if (tile != null && tile.name == name)
                {
                    cell = position;
                    return tile;
                }
            }

            Assert.Fail($"no {name} on {tilemap.name}");
            cell = default;
            return null!;
        }

        private int CountTiles(Tilemap tilemap)
        {
            var bounds = tilemap.cellBounds;
            return tilemap.GetTilesRangeCount(bounds.min, bounds.max - Vector3Int.one);
        }

        private void AssertNoMap()
        {
            Assert.That(_map.Instance == null, Is.True);
            Assert.That(_rig.Scene.MapRoot.childCount, Is.EqualTo(0));
        }

        /// <summary>One map is drawn under the map root at its origin, a copy of the location's painted prefab.</summary>
        private void AssertDrawn(string locationKey)
        {
            var drawn = _map.Instance;
            Assert.That(drawn != null, Is.True, $"{locationKey}'s map is drawn");
            Assert.That(_rig.Scene.MapRoot.childCount, Is.EqualTo(1));
            Assert.That(drawn!.transform.parent, Is.EqualTo(_rig.Scene.MapRoot));
            Assert.That(drawn.transform.localPosition, Is.EqualTo(Vector3.zero));
            AssertSameMap(drawn, Asset(locationKey).Map!);
        }

        private void AssertSameMap(LocationMap drawn, LocationMap prefab)
        {
            Assert.That(drawn, Is.Not.SameAs(prefab), "an instance, not the prefab");
            Assert.That(drawn.Ground.cellBounds, Is.EqualTo(prefab.Ground.cellBounds));
            // The same cells hold ground; which tile may differ (a blend tile's cells hold its Under in play).
            Assert.That(CountTiles(drawn.Ground), Is.EqualTo(CountTiles(prefab.Ground)));
            Assert.That(drawn.Walls.cellBounds, Is.EqualTo(prefab.Walls.cellBounds));
            foreach (var cell in prefab.Walls.cellBounds.allPositionsWithin)
            {
                Assert.That(drawn.Walls.HasTile(cell), Is.EqualTo(prefab.Walls.HasTile(cell)), $"wall at {cell}");
            }
        }
    }
}
