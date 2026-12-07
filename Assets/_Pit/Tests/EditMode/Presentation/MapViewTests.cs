using System.Collections.Generic;
using NUnit.Framework;
using Pit.App;
using Pit.Presentation;
using Pit.Presentation.Map;
using Pit.Presentation.Settings;
using Pit.Sim.Content;
using Pit.Sim.Locations;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Tilemaps;
using VContainer;
using VContainer.Unity;

namespace Pit.Tests.Presentation
{
    public sealed class MapViewTests
    {
        private readonly int2[] _fieldWalls = { new int2(5, 5), new int2(5, 6), new int2(6, 5), new int2(14, 3) };

        private SimTestWorld _sim = null!;
        private PresentationRig _rig = null!;
        private WatchedLocation _watched = null!;
        private MapView _map = null!;

        [SetUp]
        public void CreateWorld()
        {
            var content = new TestContent().Create();
            content.Locations.Find(location => location.Key == "field").BlockedCells.AddRange(_fieldWalls);
            _sim = new SimTestWorld(content);
            _rig = new PresentationRig();
            _watched = new WatchedLocation(_sim.World);
            _map = new MapView(_sim.World, _watched, _rig.Scene, _rig.Config);
        }

        [TearDown]
        public void DisposeWorld()
        {
            _rig.Dispose();
            _sim.Dispose();
        }

        [Test]
        public void BeforeFirstTick_NotALocation()
        {
            Draw();

            Assert.That(_watched.IsLocation, Is.False);
            Assert.That(_watched.Changed, Is.False);
            AssertEmpty();
        }

        [Test]
        public void HubView_DrawsNothing()
        {
            _sim.Tick();

            Draw();

            Assert.That(_watched.IsLocation, Is.False);
            Assert.That(_watched.Group, Is.EqualTo(Entity.Null));
            AssertEmpty();
        }

        [Test]
        public void WatchedGroupInHub_DrawsNothing()
        {
            var group = _sim.CreateGroup(_sim.Hire("a", "warrior"));
            _sim.Observe(group);

            Draw();

            Assert.That(_watched.Group, Is.EqualTo(group));
            Assert.That(_watched.IsLocation, Is.False);
            AssertEmpty();
        }

        [Test]
        public void WatchedLocation_DrawsFloorAndWalls()
        {
            var group = SendAndWatch("a", "field");

            Draw();

            var field = _sim.EntityManager.GetComponentData<Location>(_sim.GetLocation("field"));
            Assert.That(_watched.Changed, Is.True);
            Assert.That(_watched.IsLocation, Is.True);
            Assert.That(_watched.Group, Is.EqualTo(group));
            Assert.That(_watched.Index, Is.EqualTo(field.Index));
            Assert.That(_watched.ContentIndex, Is.EqualTo(field.ContentIndex));
            Assert.That(_watched.Origin, Is.EqualTo(field.Origin));
            AssertDrawn("field");
        }

        [Test]
        public void SwitchToHub_ClearsMap()
        {
            SendAndWatch("a", "field");
            Draw();

            _sim.Observe(Entity.Null);
            Draw();

            Assert.That(_watched.Changed, Is.True);
            AssertEmpty();
        }

        [Test]
        public void WatchedGroupRecalled_ClearsMap()
        {
            var group = SendAndWatch("a", "field");
            Draw();

            _sim.Recall(group);
            Draw();

            Assert.That(_watched.IsLocation, Is.False);
            AssertEmpty();
        }

        [Test]
        public void ObservedGroupDestroyed_ClearsMap()
        {
            var group = SendAndWatch("a", "field");
            Draw();

            // ObservedGroup still names the destroyed entity: a stale reference must read as the hub view.
            _sim.EntityManager.DestroyEntity(group);
            Assert.DoesNotThrow(Draw);

            Assert.That(_watched.Changed, Is.True);
            Assert.That(_watched.IsLocation, Is.False);
            Assert.That(_watched.Group, Is.EqualTo(Entity.Null));
            AssertEmpty();
        }

        [Test]
        public void SwitchToAnotherLocation_Redraws()
        {
            SendAndWatch("a", "field");
            Draw();

            SendAndWatch("b", "cellar");
            Draw();

            Assert.That(_watched.Changed, Is.True);
            AssertDrawn("cellar");
        }

        [Test]
        public void SameLocation_NotRedrawn()
        {
            SendAndWatch("a", "field");
            Draw();
            var marker = new Vector3Int(-1, -1, 0);
            var markerTile = _rig.CreateTile(Color.red);
            _rig.Scene.FloorTilemap.SetTile(marker, markerTile);

            _sim.Tick();
            Draw();

            Assert.That(_watched.Changed, Is.False);
            Assert.That(_rig.Scene.FloorTilemap.GetTile(marker), Is.EqualTo(markerTile));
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

            AssertDrawn("field");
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

        private void AssertEmpty()
        {
            Assert.That(_rig.Scene.FloorTilemap.GetUsedTilesCount(), Is.EqualTo(0));
            Assert.That(_rig.Scene.WallTilemap.GetUsedTilesCount(), Is.EqualTo(0));
        }

        /// <summary>A floor tile on every walkable cell and a wall tile on every blocked cell of the location, nothing else.</summary>
        private void AssertDrawn(string locationKey)
        {
            var content = _sim.GetSingleton<ContentDatabase>().Blob;
            ref var location = ref content.Value.Locations[content.Value.FindLocation(new ContentId(locationKey))];
            var floor = _rig.Scene.FloorTilemap;
            var walls = _rig.Scene.WallTilemap;
            int walkableCount = 0;
            for (int y = 0; y < location.Size.y; y++)
            {
                for (int x = 0; x < location.Size.x; x++)
                {
                    var cell = new Vector3Int(x, y, 0);
                    bool isWalkable = location.Walkable[y * location.Size.x + x];
                    walkableCount += isWalkable ? 1 : 0;
                    Assert.That(floor.GetTile(cell), Is.EqualTo(isWalkable ? _rig.Config.FloorTile : null), $"floor at {cell}");
                    Assert.That(walls.GetTile(cell), Is.EqualTo(isWalkable ? null : _rig.Config.WallTile), $"wall at {cell}");
                }
            }

            int cellCount = location.Size.x * location.Size.y;
            Assert.That(CountTiles(floor) + CountTiles(walls), Is.EqualTo(cellCount));
            Assert.That(CountTiles(floor), Is.EqualTo(walkableCount));
        }

        private int CountTiles(Tilemap tilemap)
        {
            int count = 0;
            foreach (var cell in tilemap.cellBounds.allPositionsWithin)
            {
                count += tilemap.HasTile(cell) ? 1 : 0;
            }

            return count;
        }
    }
}
