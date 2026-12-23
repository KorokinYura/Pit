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
using Object = UnityEngine.Object;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// The units' shadows and health bars stay drawn merged (<see cref="UnitViewFactory"/>) whatever hid them in between, and so do
    /// the copies in a unit's outline (<see cref="UnitOutline"/>), each still with its own texture: counts the
    /// draw calls they add to a paused picture of the field, so no time is measured and a busy PC changes nothing.
    /// Drawn one by one every unit on screen adds a call for its shadow and two for its bar, merged a few all together. Run it
    /// through tools/run-editmode-tests.ps1 -Platform PlayMode.
    /// </summary>
    public sealed class MergedDrawTests
    {
        /// <summary>What <see cref="Take"/> saw.</summary>
        private sealed class Picture
        {
            public long Draws;
            public long Vertices;
            public Color32[] Pixels = System.Array.Empty<Color32>();
        }

        private const int StudioSize = 512;
        // No object of the game is on it.
        private const int StudioLayer = 31;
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
        private Camera? _studio;
        private RenderTexture? _studioTarget;
        // Undoes what a case changed in the scene.
        private System.Action? _restore;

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
            _restore?.Invoke();
            _restore = null;
            if (_studio != null)
            {
                Object.Destroy(_studio.gameObject);
                _studio = null;
            }

            if (_studioTarget != null)
            {
                _studioTarget.Release();
                Object.Destroy(_studioTarget);
                _studioTarget = null;
            }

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

        /// <summary>
        /// The outline of the hero in its gear, with one layer of another texture between the others: its copies are drawn as few
        /// times as their textures follow each other, and not a pixel differs from the same copies drawn one by one, so none is
        /// drawn with another's texture; also after the outline was on an enemy.
        /// </summary>
        [UnityTest]
        public IEnumerator OutlineCopies_Merged_SamePictureAsOneByOne()
        {
            yield return StartWithUnits();
            // The last frame of the clip before the pause is drawn.
            yield return Settle();
            var units = _game.Container.Resolve<UnitViews>();
            Assert.That(units.TryGetView(units.Visible.First(unit => unit.IsCharacter).Entity, out var hero), Is.True);
            Assert.That(units.TryGetView(_spawned[0], out var enemy), Is.True);
            var outline = _game.Container.Resolve<UnitOutline>();
            var other = hero!.Renderers[(int)UnitLayer.Cloak];
            Assert.That(other.enabled, Is.False, "precondition: a layer to spare");
            CreateStudio(hero);
            using var frames = new RenderedFrames(_game, _studio!, StudioSize, StudioSize, MeasuredFrames);
            _restore = () =>
            {
                outline.Hide();
                other.enabled = false;
                other.sprite = null;
            };
            other.sprite = _game.Container.Resolve<PresentationConfig>().HealthBarFrame;
            other.enabled = true;

            outline.Show(hero);
            yield return Compare("first shown");
            outline.Show(enemy!);
            yield return Settle();
            outline.Hide();
            yield return Settle();
            outline.Show(hero);
            yield return Compare("after an enemy");

            IEnumerator Compare(string state)
            {
                var copies = hero.Layers.GetComponentsInChildren<SpriteRenderer>().Where(copy => copy.enabled && !hero.Renderers.Contains(copy)).OrderBy(copy => copy.sortingOrder).ToList();
                var textures = copies.Select(copy => copy.sprite.texture).ToList();
                int runs = 1 + Enumerable.Range(1, textures.Count - 1).Count(i => textures[i] != textures[i - 1]);
                Assert.That(runs, Is.EqualTo(3), "precondition: another texture between two layers of the units' atlas");
                var merged = new Picture();
                yield return Take(frames, copies, merged);
                var clones = copies.Select(Clone).ToList();
                var single = new Picture();
                yield return Take(frames, clones, single);
                clones.ForEach(clone => Object.Destroy(clone.gameObject));

                int different = Enumerable.Range(0, merged.Pixels.Length).Count(i => !merged.Pixels[i].Equals(single.Pixels[i]));
                int drawn = merged.Pixels.Count(pixel => !pixel.Equals(merged.Pixels[0]));
                TestContext.WriteLine($"{state}: {copies.Count} copies of {string.Join(", ", copies.Select(copy => copy.sprite.name).Distinct())} took {merged.Draws} draws, {merged.Vertices} vertices; one by one {single.Draws} draws, {single.Vertices} vertices; {different} of {drawn} drawn pixels differ");
                Assert.That(single.Draws, Is.EqualTo(copies.Count), "one by one");
                Assert.That(merged.Draws, Is.EqualTo(runs), "a draw for each texture that follows another");
                Assert.That(merged.Vertices, Is.EqualTo(copies.Sum(copy => copy.sprite.vertices.Length)), "every copy is drawn");
                Assert.That(drawn, Is.GreaterThan(0), "something is in the picture");
                Assert.That(different, Is.Zero, "the same picture");
            }
        }

        /// <summary>A camera that sees only what is put on its layer, before a plain background, with the view in its middle.</summary>
        private void CreateStudio(UnitView view)
        {
            _studio = new GameObject("Studio").AddComponent<Camera>();
            _studio.enabled = false;
            _studio.orthographic = true;
            // World units: a sheet's pixel is two of the picture's.
            _studio.orthographicSize = 1f;
            _studio.clearFlags = CameraClearFlags.SolidColor;
            _studio.backgroundColor = Color.blue;
            _studio.cullingMask = 1 << StudioLayer;
            _studioTarget = new RenderTexture(StudioSize, StudioSize, 24);
            _studio.targetTexture = _studioTarget;
            var middle = view.Body.bounds.center;
            _studio.transform.position = new Vector3(middle.x, middle.y, -10f);
        }

        /// <summary>The same sprite in the same place, without the property block that has it merged.</summary>
        private SpriteRenderer Clone(SpriteRenderer copy)
        {
            var clone = new GameObject("Clone").AddComponent<SpriteRenderer>();
            clone.transform.SetParent(copy.transform.parent, false);
            clone.transform.localPosition = copy.transform.localPosition;
            clone.sprite = copy.sprite;
            clone.color = copy.color;
            clone.sharedMaterial = copy.sharedMaterial;
            clone.sortingLayerID = copy.sortingLayerID;
            clone.sortingOrder = copy.sortingOrder;
            clone.spriteSortPoint = copy.spriteSortPoint;
            return clone;
        }

        /// <summary>The studio's picture of these renderers alone, and what they add to the draws and vertices of the empty one.</summary>
        private IEnumerator Take(RenderedFrames frames, List<SpriteRenderer> renderers, Picture picture)
        {
            yield return Settle(frames);
            long emptyDraws = frames.DrawCalls.Last();
            long emptyVertices = frames.Vertices.Last();
            int layer = renderers[0].gameObject.layer;
            renderers.ForEach(renderer => renderer.gameObject.layer = StudioLayer);
            yield return Settle(frames);
            picture.Draws = frames.DrawCalls.Last() - emptyDraws;
            picture.Vertices = frames.Vertices.Last() - emptyVertices;
            var image = _game.Capture(_studio!);
            picture.Pixels = image.GetPixels32();
            Object.Destroy(image);
            renderers.ForEach(renderer => renderer.gameObject.layer = layer);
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
            return Settle(_frames!);
        }

        private IEnumerator Settle(RenderedFrames frames)
        {
            for (int frame = 0; frame < SettleFrames; frame++)
            {
                yield return frames.Next(false);
            }

            yield return frames.Next(true);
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
