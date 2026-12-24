using System.Collections.Generic;
using System.Linq;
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
        private PropIndex _props = null!;
        private BlobAssetReference<ContentBlob> _replacement;

        [SetUp]
        public void CreateWorld()
        {
            _sim = new SimTestWorld();
            _rig = new PresentationRig();
            _watched = new WatchedLocation(_sim.World);
            _props = new PropIndex();
            _map = _rig.CreateMapView(_sim, _watched, _props);
        }

        [TearDown]
        public void DisposeWorld()
        {
            _map.Dispose();
            if (_replacement.IsCreated)
            {
                _replacement.Dispose();
            }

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
        public void StartInHubView_DrawsHubMap()
        {
            _sim.Tick();

            Draw();

            Assert.That(_watched.Changed, Is.True, "the first frame of the hub view draws it");
            Assert.That(_watched.IsHub, Is.True);
            Assert.That(_watched.Group, Is.EqualTo(Entity.Null));
            AssertDrawn("hub");
            Assert.That(_props.Count, Is.GreaterThan(0), "the drawn map's props are read after drawing");
        }

        [Test]
        public void WatchedGroupInHub_DrawsHubMap()
        {
            var group = _sim.CreateGroup(_sim.Hire("a", "warrior"));
            _sim.Observe(group);

            Draw();

            Assert.That(_watched.Group, Is.EqualTo(group));
            Assert.That(_watched.IsLocation, Is.False);
            Assert.That(_watched.IsHub, Is.True);
            AssertDrawn("hub");
        }

        [Test]
        public void HubView_IsHubTrue_IsLocationFalse_IndexMinusOne_SizeOfHub()
        {
            _sim.Tick();

            Draw();

            var hub = HubBlobIndex(out var size, out var entry);
            Assert.That(_watched.IsHub, Is.True);
            Assert.That(_watched.IsLocation, Is.False, "nothing that acts in a location acts in the hub");
            Assert.That(_watched.Index, Is.EqualTo(-1));
            Assert.That(_watched.Origin, Is.EqualTo(float2.zero));
            Assert.That(_watched.ContentIndex, Is.EqualTo(hub));
            Assert.That(_watched.Size, Is.EqualTo(size));
            Assert.That(_watched.Entry, Is.EqualTo(entry));
            Assert.That(_watched.Id, Is.EqualTo(new ContentId("hub")));

            SendAndWatch("a", "field");
            Draw();

            Assert.That(_watched.IsHub, Is.False);
            Assert.That(_watched.IsLocation, Is.True);
            Assert.That(_watched.Id, Is.EqualTo(new ContentId("field")));
        }

        [Test]
        public void HubView_DrawsHubMap_LocationReplacesIt()
        {
            _sim.Tick();
            Draw();
            var village = _map.Instance;

            SendAndWatch("a", "field");
            Draw();

            Assert.That(_watched.Changed, Is.True);
            Assert.That(village == null, Is.True, "the village's map is destroyed");
            AssertDrawn("field");

            _sim.Observe(Entity.Null);
            Draw();

            Assert.That(_watched.Changed, Is.True);
            AssertDrawn("hub");
        }

        [Test]
        public void HubView_Rebake_Redraws()
        {
            _sim.Tick();
            Draw();
            var drawn = _map.Instance;

            // A re-bake of the same content: a new content entity and blob.
            var content = _sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            _sim.EntityManager.DestroyEntity(content.GetSingletonEntity());
            _replacement = new ContentBlobBuilder().Build(new TestContent().Create());
            _sim.EntityManager.AddComponentData(_sim.EntityManager.CreateEntity(), new ContentDatabase { Blob = _replacement });
            Draw();

            Assert.That(_watched.Changed, Is.True);
            Assert.That(drawn == null, Is.True, "the old village is destroyed");
            AssertDrawn("hub");
        }

        [Test]
        public void HubView_ContentGap_KeepsDrawnMap()
        {
            _sim.Tick();
            Draw();
            var drawn = _map.Instance;

            var content = _sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            _sim.EntityManager.DestroyEntity(content.GetSingletonEntity());
            Draw();

            Assert.That(_watched.Changed, Is.False);
            Assert.That(_watched.IsHub, Is.True, "the reading freezes");
            Assert.That(_watched.Id, Is.EqualTo(new ContentId("hub")));
            Assert.That(_map.Instance, Is.SameAs(drawn));
            Assert.That(drawn != null, Is.True, "the drawn village is kept");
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

        [TestCase("hub")]
        [TestCase("field")]
        [TestCase("cellar")]
        public void DrawnMap_WallsAndDecorUseThePlantMaterial(string locationKey)
        {
            DrawLocation(locationKey);

            Assert.That(MaterialOf(_map.Instance!.Walls), Is.SameAs(_rig.Wind.PlantMaterial));
            Assert.That(MaterialOf(_map.Instance.Decor), Is.SameAs(_rig.Wind.PlantMaterial));
        }

        [TestCase("hub")]
        [TestCase("field")]
        [TestCase("cellar")]
        public void DrawnMap_GroundKeepsItsMaterial(string locationKey)
        {
            DrawLocation(locationKey);

            var painted = MaterialOf(Asset(locationKey).Map!.Ground);
            Assert.That(painted, Is.Not.SameAs(_rig.Wind.PlantMaterial));
            foreach (var renderer in _map.Instance!.GetComponentsInChildren<TilemapRenderer>())
            {
                // The ground, its blends and a hall's walls: no tilemap but Walls and Decor sways.
                var tilemap = renderer.GetComponent<Tilemap>();
                if (tilemap != _map.Instance.Walls && tilemap != _map.Instance.Decor)
                {
                    Assert.That(renderer.sharedMaterial, Is.SameAs(painted), renderer.name);
                }
            }
        }

        /// <summary>The thousands of tufts are drawn together, not as a sprite each, on the cells they are painted on.</summary>
        [TestCase("hub")]
        [TestCase("field")]
        public void DrawnMap_TuftsOffDecor_OnTheirCells(string locationKey)
        {
            DrawLocation(locationKey);

            var placeholders = new PlaceholderTiles();
            var prefab = Asset(locationKey).Map!;
            var painted = placeholders.TuftsOn(prefab).Tufts;
            Assert.That(painted, Is.Not.Empty, "precondition: tufts are painted");
            Assert.That(placeholders.TuftsOn(_map.Instance!).Tufts, Is.Empty, "none left on Decor");
            var tufts = new DrawnTufts(_map.Instance!);
            Assert.That(tufts.Kinds, Has.Count.EqualTo(placeholders.Tufts.Count));
            foreach (var kind in tufts.Kinds)
            {
                foreach (var cell in kind.Cells)
                {
                    Assert.That(prefab.Decor.GetSprite(cell).texture, Is.SameAs(kind.Material.mainTexture), $"{kind.Material.name} at {cell}");
                }
            }

            Assert.That(tufts.Kinds.SelectMany(kind => kind.Cells), Is.EquivalentTo(painted));
            Assert.That(tufts.Mesh!.vertexCount, Is.EqualTo(4 * painted.Count), "a quad each, no more");
            TestContext.WriteLine($"[Tufts] {locationKey}: {painted.Count} tufts, {tufts.Mesh.vertexCount} vertices");
        }

        /// <summary>Past the outline the shade lies over the tufts; Decor's tint there would darken them twice.</summary>
        [Test]
        public void DrawnMap_TuftPastTheOutline_NotTinted()
        {
            var size = new int2(40, 40);
            using var maps = new TestMaps();
            var painted = maps.Create(size);
            var tuft = maps.CreateTile("tuft_tile", MapLayer.Decor, 64);
            tuft.IsTuft = true;
            // The corner cell lies past the field's rounded outline.
            var corner = Vector3Int.zero;
            painted.Decor.SetTile(corner, tuft);
            var location = ScriptableObject.CreateInstance<LocationAsset>();
            ContentCatalog? catalog = null;
            MapView? view = null;
            try
            {
                location.name = "field";
                location.Map = painted;
                location.Edges = Asset("field").Edges;
                Assert.That(location.Edges.OutlineOf(size).Distance(new float2(0.5f)), Is.GreaterThan(0f), "precondition");
                catalog = ScriptableObject.CreateInstance<ContentCatalog>();
                catalog.Assets.Add(location);
                view = _rig.CreateMapView(_sim, _watched, _props, new ContentAssetIndex(catalog));
                SendAndWatch("a", "field");
                _watched.Refresh();
                view.Sync();

                var kinds = new DrawnTufts(view.Instance!).Kinds;
                Assert.That(kinds, Has.Count.EqualTo(1));
                Assert.That(kinds[0].Cells, Is.EqualTo(new[] { corner }));
                Assert.That(kinds[0].Colors[0], Is.EqualTo(Color.white));
            }
            finally
            {
                view?.Dispose();
                Object.DestroyImmediate(catalog);
                Object.DestroyImmediate(location);
            }
        }

        /// <summary>A flat in full darkness goes with the ground, under the shade; what stands on Decor there is taken off the map.</summary>
        [Test]
        public void DrawnMap_FlatPastTheOutline_StaysUnderTheShade()
        {
            var size = new int2(80, 80);
            using var maps = new TestMaps();
            var painted = maps.Create(size);
            var pads = maps.CreateTile("pads_tile", MapLayer.Decor, 64);
            pads.Flat = pads.sprite;
            // The left corner's cells lie far past the field's rounded outline, in its full darkness.
            var corner = new Vector3Int(0, size.y - 1, 0);
            var beside = new Vector3Int(1, size.y - 1, 0);
            painted.Decor.SetTile(corner, pads);
            painted.Decor.SetTile(beside, maps.CreateTile("bush_tile", MapLayer.Decor, 64));
            var location = ScriptableObject.CreateInstance<LocationAsset>();
            ContentCatalog? catalog = null;
            MapView? view = null;
            try
            {
                location.name = "field";
                location.Map = painted;
                location.Edges = Asset("field").Edges;
                catalog = ScriptableObject.CreateInstance<ContentCatalog>();
                catalog.Assets.Add(location);
                view = _rig.CreateMapView(_sim, _watched, _props, new ContentAssetIndex(catalog));
                SendAndWatch("a", "field");
                _watched.Refresh();
                view.Sync();

                var drawn = view.Instance!;
                Assert.That(drawn.Decor.HasTile(beside), Is.False, "precondition: full darkness");
                var layer = drawn.transform.Find("Flats");
                Assert.That(layer != null, Is.True, "the flat is drawn");
                var flats = layer!.GetComponent<Tilemap>();
                Assert.That(flats.GetSprite(corner), Is.SameAs(pads.Flat));
                Assert.That(flats.GetColor(corner), Is.EqualTo(Color.white));
            }
            finally
            {
                view?.Dispose();
                Object.DestroyImmediate(catalog);
                Object.DestroyImmediate(location);
            }
        }

        /// <summary>
        /// What grows in clumps leaves the drawn Decor for strips, built by the first frame near them, the soil of what is sown blending into the
        /// ground around; the prefab stays as painted. It gets Decor's tint past the outline, since nothing shades it there.
        /// </summary>
        [Test]
        public void DrawnMap_MeadowInStrips_OnItsSoil()
        {
            var size = new int2(40, 40);
            var cell = new Vector3Int(20, 20, 0);
            var pastOutline = new Vector3Int(0, 1, 0);
            using var maps = new TestMaps();
            var painted = maps.Create(size);
            var soil = maps.CreateBlendTile("soil_tile", maps.GroundTile, 10);
            var wheat = maps.CreateMeadowTile("wheat_tile", 0, 31, soil);
            wheat.IsSown = true;
            painted.Decor.SetTile(cell, wheat);
            painted.Decor.SetTile(pastOutline, wheat);
            var location = ScriptableObject.CreateInstance<LocationAsset>();
            ContentCatalog? catalog = null;
            MapView? view = null;
            try
            {
                location.name = "field";
                location.Map = painted;
                location.Edges = Asset("field").Edges;
                Assert.That(location.Edges.OutlineOf(size).Distance(new float2(0.5f, 1.5f)), Is.GreaterThan(0f), "precondition");
                catalog = ScriptableObject.CreateInstance<ContentCatalog>();
                catalog.Assets.Add(location);
                view = _rig.CreateMapView(_sim, _watched, _props, new ContentAssetIndex(catalog));
                SendAndWatch("a", "field");
                _watched.Refresh();
                view.Sync();
                // The whole map on the screen, in the near strips.
                _rig.Scene.Camera.orthographicSize = 20f;
                _rig.Scene.FollowCamera.Lens.OrthographicSize = 20f;
                _rig.Config.GrassWideZoom = 30f;
                _rig.Meadows.Sync(false);

                var drawn = view.Instance!;
                Assert.That(drawn.Decor.HasTile(cell), Is.False);
                Assert.That(drawn.transform.Find("Blend soil_tile").GetComponent<Tilemap>().HasTile(cell), Is.True, "the soil blends");
                Assert.That(painted.Decor.GetTile(cell), Is.SameAs(wheat));
                Assert.That(painted.Ground.GetTile(cell), Is.SameAs(maps.GroundTile));
                var meadows = new MeadowMeshes(drawn);
                Assert.That(meadows.Count, Is.EqualTo(2));
                Assert.That(meadows.Clumps.Where(clump => clump.Cell == cell).Select(clump => clump.Tint), Is.Not.Empty.And.All.EqualTo(Color.white));
                Assert.That(meadows.Clumps.Where(clump => clump.Cell == pastOutline).Select(clump => clump.Tint.g), Is.Not.Empty.And.All.LessThan(0.99f), "darkened past the outline");
                var mesh = meadows.Near[0].Mesh;

                view.Dispose();
                view = null;

                Assert.That(mesh == null, Is.True, "the strips go with the map");
            }
            finally
            {
                view?.Dispose();
                Object.DestroyImmediate(catalog);
                Object.DestroyImmediate(location);
            }
        }

        /// <summary>
        /// A pond leaves the drawn Ground: what lies under it is in its cells and the ground around blends into that; a meadow beside
        /// it keeps off it. The prefab stays as painted, and nothing of the pond is left after the visit.
        /// </summary>
        [Test]
        public void DrawnMap_WaterOnItsUnder_GoesWithTheMap()
        {
            using var maps = new TestMaps();
            var painted = maps.Create(new int2(40, 40));
            var deep = maps.CreateWaterTile("water_tile", WaterDepth.Deep, maps.CreateWaterLook("pond"), maps.GroundTile);
            var road = maps.CreateBlendTile("road_tile", maps.GroundTile, 10);
            var grass = maps.CreateMeadowTile("grass_tile", 0, 31);
            for (int y = 18; y <= 22; y++)
            {
                for (int x = 18; x <= 22; x++)
                {
                    painted.Ground.SetTile(new Vector3Int(x, y, 0), deep);
                    painted.Decor.SetTile(new Vector3Int(x + 5, y, 0), grass);
                }

                painted.Ground.SetTile(new Vector3Int(17, y, 0), road);
            }

            var location = ScriptableObject.CreateInstance<LocationAsset>();
            ContentCatalog? catalog = null;
            MapView? view = null;
            try
            {
                location.name = "field";
                location.Map = painted;
                location.Edges = Asset("field").Edges;
                catalog = ScriptableObject.CreateInstance<ContentCatalog>();
                catalog.Assets.Add(location);
                view = _rig.CreateMapView(_sim, _watched, _props, new ContentAssetIndex(catalog));
                SendAndWatch("a", "field");
                _watched.Refresh();
                view.Sync();
                _rig.Scene.Camera.orthographicSize = 20f;
                _rig.Scene.FollowCamera.Lens.OrthographicSize = 20f;
                _rig.Config.GrassWideZoom = 30f;
                _rig.Meadows.Sync(false);

                var drawn = view.Instance!;
                var cell = new Vector3Int(20, 20, 0);
                Assert.That(drawn.Ground.GetTile(cell), Is.SameAs(maps.GroundTile));
                Assert.That(painted.Ground.GetTile(cell), Is.SameAs(deep), "the prefab stays as painted");
                Assert.That(drawn.transform.Find("Blend road_tile").GetComponent<Tilemap>().HasTile(new Vector3Int(17, 20, 0)), Is.True, "the road blends into what lies under the water");
                Assert.That(new MeadowMeshes(drawn).Clumps.Select(clump => clump.Cell.x), Is.Not.Empty.And.All.GreaterThan(22), "the meadow keeps off the water");
                Assert.That(_rig.Waters.TryGetShallow(new int2(20, 20), out _), Is.False);
                var water = drawn.transform.Find("Waters").GetComponentInChildren<MeshRenderer>();
                var material = water.sharedMaterial;
                var picture = material.GetTexture("_Baked");
                var mesh = water.GetComponent<MeshFilter>().sharedMesh;
                Assert.That(picture != null && mesh != null, Is.True, "precondition");

                view.Dispose();
                view = null;

                Assert.That(material == null && picture == null && mesh == null, Is.True, "the water goes with the map");
            }
            finally
            {
                view?.Dispose();
                Object.DestroyImmediate(catalog);
                Object.DestroyImmediate(location);
            }
        }

        [Test]
        public void LocationSwitch_TuftsGo()
        {
            var field = SendAndWatch("a", "field");
            Draw();
            var first = new DrawnTufts(_map.Instance!);
            Assert.That(first.Kinds, Is.Not.Empty);

            int materials = 0;
            int meshes = 0;
            for (int visit = 0; visit < 3; visit++)
            {
                _sim.Observe(Entity.Null);
                Draw();
                if (visit == 0)
                {
                    Assert.That(first.Renderer == null, Is.True, "the field's tufts are destroyed");
                    Assert.That(first.Mesh == null, Is.True, "their mesh");
                    Assert.That(first.Kinds.All(kind => kind.Material == null), Is.True, "and their materials");
                }

                _sim.Observe(field);
                Draw();
                int living = Resources.FindObjectsOfTypeAll<Material>().Length;
                Assert.That(visit == 0 || living == materials, Is.True, $"visit {visit}: {living} materials, {materials} before");
                materials = living;
                int livingMeshes = Resources.FindObjectsOfTypeAll<Mesh>().Length;
                Assert.That(visit == 0 || livingMeshes == meshes, Is.True, $"visit {visit}: {livingMeshes} meshes, {meshes} before");
                meshes = livingMeshes;
            }
        }

        [Test]
        public void Prefab_KeepsItsMaterial()
        {
            DrawLocation("field");

            var prefab = Asset("field").Map!;
            Assert.That(MaterialOf(_map.Instance!.Walls), Is.Not.SameAs(MaterialOf(prefab.Walls)), "the drawn map has another");
            Assert.That(MaterialOf(prefab.Walls), Is.SameAs(MaterialOf(prefab.Ground)));
            Assert.That(MaterialOf(prefab.Decor), Is.SameAs(MaterialOf(prefab.Ground)));
        }

        [Test]
        public void EdgePlants_UseThePlantMaterial()
        {
            DrawLocation("field");

            // The painted map's own: the test content's field is smaller.
            var painted = Asset("field").Map!.Ground.cellBounds;
            int past = 0;
            foreach (var tilemap in _map.Instance!.GetComponentsInChildren<Tilemap>())
            {
                foreach (var cell in tilemap.cellBounds.allPositionsWithin)
                {
                    bool isPast = cell.x < painted.xMin || cell.y < painted.yMin || cell.x >= painted.xMax || cell.y >= painted.yMax;
                    var sprite = isPast ? tilemap.GetSprite(cell) : null;
                    if (sprite != null && sprite.GetSecondaryTextureCount() > 0)
                    {
                        past++;
                        Assert.That(MaterialOf(tilemap), Is.SameAs(_rig.Wind.PlantMaterial), $"{sprite.name} at {cell} on {tilemap.name}");
                    }
                }
            }

            Assert.That(past, Is.GreaterThan(100), "a forest stands past the field");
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

        /// <summary>The bridge's deck and the lily pads leave Decor for the ground, the rails stay; the prefab keeps what is painted.</summary>
        [Test]
        public void DrawnMap_WhatLiesFlatIsOnTheGround()
        {
            SendAndWatch("a", "field");

            Draw();

            var painted = Asset("field").Map!.Decor;
            var drawn = _map.Instance!;
            var flats = drawn.transform.Find("Flats");
            Assert.That(flats != null, Is.True, "the flats are drawn");
            int count = 0;
            foreach (var cell in painted.cellBounds.allPositionsWithin)
            {
                if (painted.GetTile(cell) is MapTile tile && tile.Flat != null)
                {
                    count++;
                    Assert.That(flats!.GetComponent<Tilemap>().GetSprite(cell), Is.SameAs(tile.Flat), $"{tile.name} at {cell}");
                    Assert.That(drawn.Decor.GetTile(cell), Is.SameAs(tile.sprite == tile.Flat ? null : tile), $"{tile.name} at {cell}: only a rail stands");
                }
            }

            Assert.That(count, Is.GreaterThan(22), "precondition: the bridge and lily pads");
        }

        /// <summary>
        /// The ground past the map is on the drawn Ground when it blends: one blend runs over the map's last row and the strip's
        /// first, so there is no seam along the map's edge.
        /// </summary>
        [Test]
        public void DrawnMap_EdgeBlendsIntoTheGround()
        {
            SendAndWatch("a", "field");

            Draw();

            var location = Asset("field");
            var ground = location.Edges.BottomRight!.Ground!;
            var drawn = _map.Instance!;
            var past = new Vector3Int(100, -1, 0);
            Assert.That(drawn.Ground.GetTile(past), Is.SameAs(ground.Under), "past the map, under its blend");
            var blend = drawn.transform.Find("Blend " + ground.name).GetComponent<Tilemap>();
            // The corner shared by the cells (100, -1), (101, -1), (100, 0) and (101, 0): bits 0 and 1 are the strip's.
            var sprite = blend.GetSprite(past);
            int mask = System.Array.IndexOf(ground.Blend, sprite);
            Assert.That(mask & 0b0011, Is.EqualTo(0b0011));
            int expected = 0b0011 | (HoldsGround(100) ? 0b0100 : 0) | (HoldsGround(101) ? 0b1000 : 0);
            Assert.That(mask, Is.EqualTo(expected), "and the map's own cells beside them");

            bool HoldsGround(int x) => location.Map!.Ground.GetTile(new Vector3Int(x, 0, 0)) == ground;
        }

        [Test]
        public void LocationSwitch_EdgesGo()
        {
            var field = SendAndWatch("a", "field");
            Draw();
            var fieldMap = _map.Instance!;
            var shade = new DrawnShade(fieldMap).Mesh;
            Assert.That(shade != null, Is.True, "precondition: the field's surroundings are shaded");

            var cellar = SendAndWatch("b", "cellar");
            Draw();

            Assert.That(fieldMap == null, Is.True);
            Assert.That(shade == null, Is.True, "the field's shade is destroyed");
            Assert.That(_map.Instance!.transform.Find("EdgeWalls") != null, Is.True, "the cellar ends in walls");

            // In and out again and again: the same scenery, and nothing left behind.
            int tiles = 0;
            int meshes = 0;
            int propCount = 0;
            for (int visit = 0; visit < 3; visit++)
            {
                _sim.Observe(field);
                Draw();
                int runtimeTiles = Resources.FindObjectsOfTypeAll<Tile>().Length;
                int runtimeMeshes = Resources.FindObjectsOfTypeAll<Mesh>().Length;
                Assert.That(new DrawnShade(_map.Instance!).Mesh != null, Is.True, $"visit {visit}: shaded");
                if (visit > 0)
                {
                    Assert.That(runtimeTiles, Is.EqualTo(tiles), $"visit {visit}");
                    Assert.That(runtimeMeshes, Is.EqualTo(meshes), $"visit {visit}");
                    Assert.That(_props.Count, Is.EqualTo(propCount), $"visit {visit}");
                }

                tiles = runtimeTiles;
                meshes = runtimeMeshes;
                propCount = _props.Count;
                Assert.That(_rig.Scene.MapRoot.childCount, Is.EqualTo(1));
                _sim.Observe(cellar);
                Draw();
                Assert.That(_map.Instance!.transform.Find("EdgeWalls") != null, Is.True, $"visit {visit}: walls");
                Assert.That(_rig.Scene.MapRoot.childCount, Is.EqualTo(1));
                _sim.Observe(Entity.Null);
                Draw();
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
        public void SwitchToHub_DestroysMap_DrawsHub()
        {
            SendAndWatch("a", "field");
            Draw();
            var field = _map.Instance;

            _sim.Observe(Entity.Null);
            Draw();

            Assert.That(_watched.Changed, Is.True);
            Assert.That(field == null, Is.True, "the field's map is destroyed");
            AssertDrawn("hub");
        }

        [Test]
        public void WatchedGroupRecalled_DrawsHub()
        {
            var group = SendAndWatch("a", "field");
            Draw();

            _sim.Recall(group);
            Draw();

            Assert.That(_watched.IsLocation, Is.False);
            AssertDrawn("hub");
        }

        [Test]
        public void ObservedGroupDestroyed_DrawsHub()
        {
            var group = SendAndWatch("a", "field");
            Draw();

            // ObservedGroup still names the destroyed entity: a stale reference must read as the hub view.
            _sim.EntityManager.DestroyEntity(group);
            Assert.DoesNotThrow(() => Draw());

            Assert.That(_watched.Changed, Is.True);
            Assert.That(_watched.IsLocation, Is.False);
            Assert.That(_watched.Group, Is.EqualTo(Entity.Null));
            AssertDrawn("hub");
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
        public void Held_LastMapGone_NewOneDrawnOnceLetGo()
        {
            _sim.Tick();
            Draw();
            var village = _map.Instance;
            SendAndWatch("a", "field");

            Draw(isHeld: true);

            Assert.That(village == null, Is.True, "the village's map is destroyed");
            AssertNoMap();
            Assert.That(_props.Count, Is.Zero, "nor its props left for the pointer");
            Assert.That(_map.IsAwaited, Is.True);

            Draw(isHeld: true);
            AssertNoMap();

            Draw();
            Assert.That(_watched.Changed, Is.False, "precondition: frames after the change");
            Assert.That(_map.IsAwaited, Is.False);
            AssertDrawn("field");
            var drawn = _map.Instance;

            Draw();
            Assert.That(_map.Instance, Is.SameAs(drawn), "drawn once");
        }

        /// <summary>The units are in the new place while its map is awaited: the last one's shallows must not be under them.</summary>
        [Test]
        public void Held_LastMapsWatersGone_NewOnesWithTheMap()
        {
            var inField = SendAndWatch("a", "field");
            Draw();
            Assert.That(_rig.Waters.HasShallow, Is.True, "precondition: the field has a ford");

            SendAndWatch("b", "cellar");
            Draw(isHeld: true);
            Assert.That(_rig.Waters.HasShallow, Is.False);

            _sim.Observe(inField);
            _sim.Tick();
            Draw(isHeld: true);
            Assert.That(_rig.Waters.HasShallow, Is.False, "not before its map");

            Draw();
            Assert.That(_rig.Waters.HasShallow, Is.True);
        }

        [Test]
        public void Held_WatchedElsewhereMeanwhile_OnlyTheNewestDrawn()
        {
            _sim.Tick();
            Draw();
            SendAndWatch("a", "field");
            Draw(isHeld: true);

            SendAndWatch("b", "cellar");
            Draw(isHeld: true);
            AssertNoMap();
            Draw();

            AssertDrawn("cellar");
        }

        [Test]
        public void Loop_RefreshesThenDraws()
        {
            var builder = new ContainerBuilder();
            new SimInstaller(_sim.World).Install(builder);
            new PresentationInstaller(_rig.Scene, _rig.Config, _rig.Catalog, TestSettings.Make()).Install(builder);
            builder.RegisterInstance<ISettingsStore>(new RecordingSettingsStore());
            builder.RegisterInstance(_rig.NameColors);
            using var container = builder.Build();
            var loops = container.Resolve<IReadOnlyList<ILateTickable>>();
            Assert.That(loops.Count, Is.EqualTo(1));
            Assert.That(loops[0], Is.TypeOf<PresentationLoop>());
            SendAndWatch("a", "field");

            loops[0].LateTick();

            var drawn = container.Resolve<MapView>().Instance;
            Assert.That(drawn, Is.Not.Null);
            AssertSameMap(drawn!, Asset("field"));
        }

        /// <summary>The hub's index into the content's locations, with its size and entry.</summary>
        private int HubBlobIndex(out int2 size, out float2 entry)
        {
            using var query = _sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var locations = ref query.GetSingleton<ContentDatabase>().Blob.Value.Locations;
            for (int i = 0; i < locations.Length; i++)
            {
                if (locations[i].IsHub)
                {
                    size = locations[i].Size;
                    entry = locations[i].EntryPosition;
                    return i;
                }
            }

            Assert.Fail("no hub in the content");
            size = default;
            entry = default;
            return -1;
        }

        private Entity SendAndWatch(string name, string locationKey)
        {
            var group = _sim.CreateGroup(_sim.Hire(name, "warrior"));
            _sim.SendGroup(group, locationKey);
            _sim.Observe(group);
            _sim.Tick();
            return group;
        }

        /// <summary>Watches a location, or the hub without a group, and draws its map.</summary>
        private void DrawLocation(string locationKey)
        {
            if (locationKey == "hub")
            {
                _sim.Tick();
            }
            else
            {
                SendAndWatch("a", locationKey);
            }

            Draw();
            AssertDrawn(locationKey);
        }

        private Material MaterialOf(Tilemap tilemap)
        {
            return tilemap.GetComponent<TilemapRenderer>().sharedMaterial;
        }

        private void Draw(bool isHeld = false)
        {
            _watched.Refresh();
            _map.Sync(isHeld);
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
            AssertSameMap(drawn, Asset(locationKey));
        }

        private void AssertSameMap(LocationMap drawn, LocationAsset location)
        {
            var prefab = location.Map!;
            Assert.That(drawn, Is.Not.SameAs(prefab), "an instance, not the prefab");
            // The prefab's own cells: past them the drawn map has its surroundings. The same cells hold ground; which tile may
            // differ (a blend tile's cells hold its Under in play). A prop may be left out only where it is wholly dark.
            var bounds = prefab.Ground.cellBounds;
            var size = new int2(bounds.xMax, bounds.yMax);
            var outline = location.Edges.OutlineOf(size);
            foreach (var cell in bounds.allPositionsWithin)
            {
                var prop = drawn.Walls.GetTile(cell);
                bool isLeftOut = prop == null && IsWhollyDark(new float2(cell.x + 0.5f, cell.y + 0.5f));
                if (drawn.Ground.HasTile(cell) != prefab.Ground.HasTile(cell) || (prop != prefab.Walls.GetTile(cell) && !isLeftOut))
                {
                    Assert.Fail($"{prefab.name} is drawn otherwise at {cell}");
                }
            }

            bool IsWhollyDark(float2 center)
            {
                float distance = outline.Distance(center);
                var edge = location.Edges.EdgeAt(center, size);
                // Props darken by half cells: a quarter of one before the dark already rounds to it.
                return distance > 0f && (edge == null || _rig.Config.EdgeFade.Evaluate(math.min(distance + 0.25f, edge.Depth) / edge.Depth) >= 1f);
            }
        }
    }
}
