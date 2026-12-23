using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Presentation;
using Pit.Presentation.Input;
using Pit.Presentation.Map;
using Pit.Presentation.Settings;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using VContainer;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// The units' shadows and health bars stay drawn merged (<see cref="UnitViewFactory"/>) whatever hid them in between:
    /// counts the draw calls they add to a paused picture of the field, so no time is measured and a busy PC changes nothing.
    /// Drawn one by one every unit on screen adds a call for its shadow and two for its bar, merged a few all together. Run it
    /// through tools/run-editmode-tests.ps1 -Platform PlayMode.
    /// </summary>
    public sealed class MergedDrawTests
    {
        private const int Width = 640;
        private const int Height = 480;
        private const string EnemyKey = "rat";
        private const int UnitCount = 40;
        // The units stand this near the hero (cells), all of them on screen.
        private const int SpawnDistance = 4;
        // One by one the shadows would add at least 40 draws and the bars 80.
        private const int MostDraws = UnitCount / 4;
        // A sprite has three at least.
        private const int FewestVertices = 3 * UnitCount;
        private const int MeasuredFrames = 64;
        // Frames until the counters show what a change drew.
        private const int SettleFrames = 4;

        private readonly GameScenes _game = new GameScenes();
        private readonly List<Entity> _spawned = new List<Entity>();
        private readonly List<string> _wrong = new List<string>();
        private float _timeScale;
        private bool _decisionsOff;
        private Camera? _camera;
        private RenderedFrames? _frames;
        private SimulatedKeyboard? _keyboard;
        private float? _zoomBefore;
        private GameSettings? _settings;
        private HealthBarDisplay _healthBarsBefore;

        [SetUp]
        public void SetUp()
        {
            _timeScale = Time.timeScale;
            _wrong.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = _timeScale;
            _keyboard?.Dispose();
            _keyboard = null;
            _frames?.Dispose();
            _frames = null;
            if (_zoomBefore is { } zoomBefore)
            {
                _game.SetZoom(zoomBefore);
                _zoomBefore = null;
            }

            if (_settings != null)
            {
                _settings.HealthBars = _healthBarsBefore;
                _settings = null;
            }

            if (_camera != null)
            {
                _camera.ResetAspect();
                _camera = null;
            }

            if (_decisionsOff)
            {
                RemoveSpawned();
                _game.SetDecisions(true);
                _decisionsOff = false;
            }
        }

        /// <summary>
        /// Every way a drawn shadow or bar is hidden and shown again: left Alt, the setting, a unit that lies down and stands up,
        /// and a unit that comes after another one died and takes its pooled view.
        /// </summary>
        [UnityTest]
        public IEnumerator ShadowsAndBars_HiddenAndShownAgain_StayMerged()
        {
            yield return StartWithUnits();
            yield return HoldAlt();
            yield return CountDraws("first shown");
            yield return ReleaseAlt();
            yield return HoldAlt();
            yield return CountDraws("after left Alt");
            yield return ReleaseAlt();

            foreach (var display in new[] { HealthBarDisplay.Always, HealthBarDisplay.KeyOnly, HealthBarDisplay.Always })
            {
                _settings!.HealthBars = display;
                yield return Settle();
            }

            yield return CountDraws("after the setting");

            var factory = _game.Container.Resolve<UnitViewFactory>();
            var views = DrawnViews();
            views.ForEach(view => factory.ShowStanding(view, false));
            yield return Settle();
            views.ForEach(view => factory.ShowStanding(view, true));
            yield return CountDraws("after lying down");

            RemoveSpawned();
            yield return LetRun();
            Spawn();
            yield return LetRun();
            yield return CountDraws("on pooled views");

            Assert.That(_wrong, Is.Empty);
        }

        /// <summary>The field around the hero with units that stand still, the game paused.</summary>
        private IEnumerator StartWithUnits()
        {
            if (!_game.UsesScratchSave())
            {
                Assert.Ignore("Run through tools/run-editmode-tests.ps1 -Platform PlayMode, which keeps the real save untouched.");
            }

            yield return _game.Load();
            yield return _game.StartFresh();
            _game.SetDecisions(false);
            _decisionsOff = true;
            var container = _game.Container;
            _settings = container.Resolve<GameSettings>();
            _healthBarsBefore = _settings.HealthBars;
            _settings.HealthBars = HealthBarDisplay.KeyOnly;
            _camera = container.Resolve<PresentationScene>().Camera;
            _camera.aspect = (float)Width / Height;
            _zoomBefore = _game.SetZoom(container.Resolve<PresentationConfig>().MaxZoom);
            _frames = new RenderedFrames(_game, _camera, Width, Height, MeasuredFrames);
            _keyboard = new SimulatedKeyboard();
            Spawn();
            yield return LetRun();
        }

        /// <summary>Lets the simulation tick, so the views follow what was spawned or removed, and pauses it again.</summary>
        private IEnumerator LetRun()
        {
            Time.timeScale = 1f;
            yield return _game.NextTick();
            yield return _game.NextTick();
            Time.timeScale = 0f;
        }

        /// <summary>
        /// Left Alt goes down, for longer than a tap before anything can fail: a release within a tap, the tear-down's too, would
        /// leave the details on for the fixtures after this one.
        /// </summary>
        private IEnumerator HoldAlt()
        {
            InputSystem.QueueStateEvent(_keyboard!.Device, new KeyboardState(Key.LeftAlt));
            yield return Settle();
            yield return new WaitForSecondsRealtime(_game.Container.Resolve<PresentationConfig>().DetailsTapSeconds * 2f);
            Assert.That(_game.Container.Resolve<FieldDetails>().IsShown, Is.True, "Alt shows the details");
        }

        private IEnumerator ReleaseAlt()
        {
            InputSystem.QueueStateEvent(_keyboard!.Device, new KeyboardState());
            yield return Settle();
            Assert.That(_game.Container.Resolve<FieldDetails>().IsShown, Is.False, "no details without Alt");
            Assert.That(DrawnViews().Any(view => view.IsHealthBarShown), Is.False, "nor a bar");
        }

        /// <summary>Counts what the bars add to the picture and what the shadows add, and remembers what is not drawn or not merged.</summary>
        private IEnumerator CountDraws(string state)
        {
            // The bars asked for in the last frame come with the next one.
            yield return Settle();
            var views = DrawnViews();
            Assert.That(views.Count(view => view.IsHealthBarShown), Is.EqualTo(views.Count).And.GreaterThan(UnitCount), "every unit shows its bar");
            Assert.That(views.All(view => view.Shadow.enabled), Is.True, "every unit has its shadow");
            yield return CountDraws(state, "the health bars", views.SelectMany(view => view.HealthBar.GetComponentsInChildren<SpriteRenderer>()).ToList());
            yield return CountDraws(state, "the shadows", views.Select(view => view.Shadow).ToList());
        }

        /// <summary>The draws of the picture with these renderers less those without them, so whatever else is drawn doesn't count.</summary>
        private IEnumerator CountDraws(string state, string what, List<SpriteRenderer> renderers)
        {
            // Not disabled, which is one of the things that may lose the merging.
            renderers.ForEach(renderer => renderer.forceRenderingOff = true);
            yield return Settle();
            long without = _frames!.DrawCalls.Last();
            long verticesWithout = _frames.Vertices.Last();
            renderers.ForEach(renderer => renderer.forceRenderingOff = false);
            yield return Settle();
            Assert.That(without, Is.GreaterThan(0), "the draw calls are counted, the map's at least");
            long draws = _frames.DrawCalls.Last() - without;
            long vertices = _frames.Vertices.Last() - verticesWithout;
            string count = $"{state}: {what} of {UnitCount} units and more took {draws} draws, {vertices} vertices";
            TestContext.WriteLine(count);
            // Whether they are drawn at all shows in the vertices: with loot names on the screen the merged shadows added no draw.
            if (vertices < FewestVertices || draws > MostDraws)
            {
                _wrong.Add(count);
            }
        }

        /// <summary>Draws until the counters show what was changed; the last frame is a measured one.</summary>
        private IEnumerator Settle()
        {
            for (int frame = 0; frame < SettleFrames; frame++)
            {
                yield return _frames!.Next(false);
            }

            yield return _frames!.Next(true);
        }

        private List<UnitView> DrawnViews()
        {
            var units = _game.Container.Resolve<UnitViews>();
            return units.Visible.Select(unit => units.TryGetView(unit.Entity, out var view) ? view : null).OfType<UnitView>().ToList();
        }

        private void Spawn()
        {
            var entityManager = _game.World.EntityManager;
            var location = _game.FindLocation(_game.Container.Resolve<WatchedLocation>().Index);
            var grid = _game.NavGrid(location);
            var before = new HashSet<Entity>(_game.Living(location.Index));
            var hero = before.First(entityManager.HasComponent<Character>);
            var heroCell = grid.ToCell(entityManager.GetComponentData<LocalTransform>(hero).Position.xy);
            var cells = new List<int2>();
            for (int y = -SpawnDistance; y <= SpawnDistance; y++)
            {
                for (int x = -SpawnDistance; x <= SpawnDistance; x++)
                {
                    var cell = heroCell + new int2(x, y);
                    if (math.any(cell != heroCell) && grid.AreConnected(heroCell, cell))
                    {
                        cells.Add(cell);
                    }
                }
            }

            Assert.That(cells, Is.Not.Empty, "precondition: room around the hero");
            using var contentQuery = entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            using var allocatorQuery = entityManager.CreateEntityQuery(ComponentType.ReadWrite<PersistentIdAllocator>());
            using var libraryQuery = entityManager.CreateEntityQuery(ComponentType.ReadWrite<ColliderLibraryEntry>());
            var content = contentQuery.GetSingleton<ContentDatabase>().Blob;
            ref var enemy = ref content.Value.Enemies[content.Value.FindEnemy(new ContentId(EnemyKey))];
            var colliders = new ColliderLibraryEditor(entityManager.GetBuffer<ColliderLibraryEntry>(libraryQuery.GetSingletonEntity()));
            var collider = colliders.GetUnitSphere(enemy.BodyRadius, TeamKind.Enemies);
            using var commands = new EntityCommandBuffer(Allocator.Temp);
            var factory = new UnitFactory(commands);
            for (int i = 0; i < UnitCount; i++)
            {
                ulong persistentId = allocatorQuery.GetSingletonRW<PersistentIdAllocator>().ValueRW.Allocate();
                factory.CreateEnemy(ref enemy, location.Index, -1, grid.ToWorld(cells[i % cells.Count]), persistentId, collider);
            }

            commands.Playback(entityManager);
            _spawned.AddRange(_game.Living(location.Index).Where(unit => !before.Contains(unit)));
        }

        private void RemoveSpawned()
        {
            var entityManager = _game.World.EntityManager;
            foreach (var unit in _spawned.Where(entityManager.Exists))
            {
                entityManager.DestroyEntity(unit);
            }

            _spawned.Clear();
        }
    }
}
