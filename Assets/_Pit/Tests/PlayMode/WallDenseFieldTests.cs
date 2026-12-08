using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using NUnit.Framework;
using Pit.DevTools;
using Pit.Presentation;
using Pit.Presentation.Follow;
using Pit.Presentation.Map;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Navigation;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.Tilemaps;
using VContainer;
using Random = Unity.Mathematics.Random;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// The frame time of the shipped field drawn with 250 units, in a rendered play mode run: walls and decor sort every
    /// tile as a sprite (Individual mode), units walk among them, and the camera zooms out to MaxZoom (since Large maps
    /// Task 10 only part of the 200×200 field is on screen there). Run it through
    /// tools/run-editmode-tests.ps1 -Platform PlayMode (it renders, and keeps the real save untouched). Play mode, and so
    /// the world and the loaded scenes, last the whole run, and the order of the fixtures is not guaranteed (Unity's NUnit
    /// takes [Order] on methods only): it starts the game itself whatever ran before (Quick start), and its tear-down gives
    /// the world back as it found it (decisions on, its rats gone, no walk orders left), so
    /// <see cref="SliceSmokeTests"/> may run before or after it.
    /// </summary>
    [Category("Performance")]
    public sealed class WallDenseFieldTests
    {
        private const string FieldKey = "field";
        private const string EnemyKey = "rat";
        private const int UnitCount = 250;
        private const int WarmUpFrames = 120;
        private const int MeasuredFrames = 600;
        // Units get a new walk target this often (frames), so they keep walking among the walls and props.
        private const int OrderFrames = 120;
        // 60 frames a second.
        private const double FrameCeilingMs = 1000.0 / 60.0;
        private const float EntrySeconds = 30f;
        private const float EntryTimeScale = 4f;

        private readonly GameScenes _game = new GameScenes();
        private readonly List<Entity> _spawned = new List<Entity>();
        private float _timeScale;
        private bool _decisionsOff;
        private int _locationIndex = -1;

        [SetUp]
        public void SetUp()
        {
            _timeScale = Time.timeScale;
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = _timeScale;
            if (_decisionsOff)
            {
                _game.SetDecisions(true);
                _decisionsOff = false;
            }

            if (_locationIndex >= 0)
            {
                RemoveSpawnedAndOrders(_game.World.EntityManager);
                _locationIndex = -1;
            }
        }

        [UnityTest]
        public IEnumerator WallDenseMap_250Units_FrameUnderCeiling()
        {
            if (!_game.UsesScratchSave())
            {
                Assert.Ignore("Run through tools/run-editmode-tests.ps1 -Platform PlayMode, which keeps the real save untouched.");
            }

            yield return _game.Load();
            var entityManager = _game.World.EntityManager;
            var container = _game.Container;
            var watched = container.Resolve<WatchedLocation>();
            container.Resolve<QuickStart>().Start();
            Time.timeScale = EntryTimeScale;
            float deadline = Time.realtimeSinceStartup + EntrySeconds;
            while (!watched.IsLocation && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(watched.IsLocation, Is.True, "Quick start got the hero into the field");
            Time.timeScale = 1f;
            var location = _game.FindLocation(watched.Index);
            Assert.That(location.DefinitionId, Is.EqualTo(new ContentId(FieldKey)), "the watched location is the field");

            // Nobody fights, so all 250 stay; the test orders every unit to walk instead.
            _game.SetDecisions(false);
            _decisionsOff = true;
            _locationIndex = watched.Index;
            var grid = _game.NavGrid(location);
            var random = new Random(1);
            var characterCell = grid.ToCell(entityManager.GetComponentData<LocalTransform>(FindCharacter(entityManager, watched.Index)).Position.xy);
            var cells = WalkableCells(grid, characterCell);
            SpawnUpTo(entityManager, location, cells, grid, ref random);

            // Zoomed out as far as a player can: since Large maps Task 10 only part of the field is on screen.
            var camera = container.Resolve<CameraRig>();
            var config = container.Resolve<PresentationConfig>();
            camera.Zoom((config.MaxZoom - camera.CurrentZoom) / config.ZoomStep);
            var scene = container.Resolve<PresentationScene>();
            var map = container.Resolve<MapView>().Instance;
            Assert.That(map, Is.Not.Null, "the field's map is drawn");

            // Every frame also renders the main camera into a texture, as the game view would: a batchmode editor has no
            // Game view, so nothing else renders it.
            int width = scene.Camera.pixelWidth > 0 ? scene.Camera.pixelWidth : 1280;
            int height = scene.Camera.pixelHeight > 0 ? scene.Camera.pixelHeight : 720;
            var target = new RenderTexture(width, height, 24);
            var frameMs = new List<double>();
            var renderMs = new List<double>();
            try
            {
                for (int frame = 0; frame < WarmUpFrames + MeasuredFrames; frame++)
                {
                    // Harness work inside the measured frames: new walk targets for every unit, then their paths.
                    if (frame % OrderFrames == 0)
                    {
                        OrderWalks(entityManager, watched.Index, cells, grid, ref random);
                    }

                    long start = Stopwatch.GetTimestamp();
                    _game.Render(scene.Camera, target);
                    double rendered = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
                    yield return null;
                    if (frame >= WarmUpFrames)
                    {
                        frameMs.Add(Time.unscaledDeltaTime * 1000.0);
                        renderMs.Add(rendered);
                    }
                }
            }
            finally
            {
                target.Release();
                Object.Destroy(target);
            }

            int living = _game.Living(watched.Index).Length;
            var units = container.Resolve<UnitViews>();
            int walls = CountTiles(map!.Walls);
            int decor = CountTiles(map.Decor);
            var size = map.Ground.cellBounds.size;
            double average = frameMs.Average();
            double worst = frameMs.Max();
            // The measured frames start on an order frame (WarmUpFrames is a multiple of OrderFrames).
            Assert.That(WarmUpFrames % OrderFrames, Is.Zero, "the measured frames start on an order frame");
            int worstAfterOrder = frameMs.IndexOf(worst) % OrderFrames;
            TestContext.WriteLine($"[Perf] rendered field ({size.x}x{size.y} cells, {walls} wall and {decor} decor tiles) at {width}x{height} pixels, {living} living units walking ({units.Visible.Count} views; only the hero wears gear, the rest are rats), zoomed out to {camera.CurrentZoom} (MaxZoom), {MeasuredFrames} frames, including the harness ordering every unit a new walk every {OrderFrames} frames: {average:F2} ms per frame (average), worst {worst:F2} ms ({worstAfterOrder} frames after a walk order); of it the camera render {renderMs.Average():F2} ms (average), worst {renderMs.Max():F2} ms");
            Assert.That(living, Is.GreaterThanOrEqualTo(UnitCount), "every unit stayed");
            Assert.That(average, Is.LessThan(FrameCeilingMs));
        }

        /// <summary>How many cells of a tilemap hold a tile (GetUsedTilesCount counts distinct tile assets instead).</summary>
        private int CountTiles(Tilemap tilemap)
        {
            int count = 0;
            foreach (var cell in tilemap.cellBounds.allPositionsWithin)
            {
                count += tilemap.HasTile(cell) ? 1 : 0;
            }

            return count;
        }

        /// <summary>A living character of the location (Quick start sends one hero).</summary>
        private Entity FindCharacter(EntityManager entityManager, int locationIndex)
        {
            foreach (var unit in _game.Living(locationIndex))
            {
                if (entityManager.HasComponent<Character>(unit))
                {
                    return unit;
                }
            }

            Assert.Fail("no living character in the field");
            return Entity.Null;
        }

        /// <summary>The walkable cells a unit standing on <paramref name="from"/> can walk to.</summary>
        private List<int2> WalkableCells(NavGridView grid, int2 from)
        {
            var cells = new List<int2>();
            for (int y = 0; y < grid.Size.y; y++)
            {
                for (int x = 0; x < grid.Size.x; x++)
                {
                    var cell = new int2(x, y);
                    if (grid.AreConnected(from, cell))
                    {
                        cells.Add(cell);
                    }
                }
            }

            Assert.That(cells, Is.Not.Empty, "the hero stands on walkable ground");
            return cells;
        }

        /// <summary>
        /// Spawns rats (not tied to a spawn slot) on random walkable cells until the location holds 250 living units, and
        /// remembers them for the tear-down.
        /// </summary>
        private void SpawnUpTo(EntityManager entityManager, Location location, List<int2> cells, NavGridView grid, ref Random random)
        {
            using var contentQuery = entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            var content = contentQuery.GetSingleton<ContentDatabase>().Blob;
            int enemyIndex = content.Value.FindEnemy(new ContentId(EnemyKey));
            ref var enemy = ref content.Value.Enemies[enemyIndex];
            using var allocatorQuery = entityManager.CreateEntityQuery(ComponentType.ReadWrite<PersistentIdAllocator>());
            using var libraryQuery = entityManager.CreateEntityQuery(ComponentType.ReadWrite<ColliderLibraryEntry>());
            var colliders = new ColliderLibraryEditor(entityManager.GetBuffer<ColliderLibraryEntry>(libraryQuery.GetSingletonEntity()));
            var collider = colliders.GetUnitSphere(enemy.BodyRadius, TeamKind.Enemies);
            var before = new HashSet<Entity>(_game.Living(location.Index));
            int missing = UnitCount - before.Count;
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var factory = new UnitFactory(commands);
            for (int i = 0; i < missing; i++)
            {
                ulong persistentId = allocatorQuery.GetSingletonRW<PersistentIdAllocator>().ValueRW.Allocate();
                var cell = cells[random.NextInt(cells.Count)];
                factory.CreateEnemy(ref enemy, location.Index, -1, grid.ToWorld(cell), persistentId, collider);
            }

            commands.Playback(entityManager);
            commands.Dispose();
            var living = _game.Living(location.Index);
            _spawned.AddRange(living.Where(unit => !before.Contains(unit)));
            Assert.That(living.Length, Is.GreaterThanOrEqualTo(UnitCount), "precondition: 250 units in the field");
        }

        /// <summary>Sends every living unit of the location toward a random walkable cell.</summary>
        private void OrderWalks(EntityManager entityManager, int locationIndex, List<int2> cells, NavGridView grid, ref Random random)
        {
            foreach (var unit in _game.Living(locationIndex))
            {
                if (!entityManager.HasComponent<MoveIntent>(unit))
                {
                    continue;
                }

                var target = grid.ToWorld(cells[random.NextInt(cells.Count)]);
                entityManager.SetComponentData(unit, new MoveIntent { TargetPosition = target, StopDistance = 0f });
                entityManager.SetComponentEnabled<MoveIntent>(unit, true);
            }
        }

        /// <summary>Removes the rats this test spawned and the walk orders it gave the units that stay (their AI decides again).</summary>
        private void RemoveSpawnedAndOrders(EntityManager entityManager)
        {
            var commands = new EntityCommandBuffer(Allocator.Temp);
            foreach (var unit in _spawned)
            {
                if (entityManager.Exists(unit))
                {
                    commands.DestroyEntity(unit);
                }
            }

            commands.Playback(entityManager);
            commands.Dispose();
            _spawned.Clear();
            foreach (var unit in _game.Living(_locationIndex))
            {
                if (entityManager.HasComponent<MoveIntent>(unit))
                {
                    entityManager.SetComponentEnabled<MoveIntent>(unit, false);
                }
            }
        }
    }
}
