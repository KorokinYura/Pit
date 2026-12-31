using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using Pit.App;
using Pit.Commands;
using Pit.Presentation;
using Pit.Presentation.Follow;
using Pit.Presentation.Map;
using Pit.Presentation.Settings;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.Sim.Locations;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// What drawing the outpost costs: the worst frame of the switch into it from the village, then a short set of frames with the
    /// group in the camp among its people, the AI on, the camera at MaxZoom. Once entered for the first time in its world, whose
    /// tick makes the enemies, and once on a return after it froze, whose tick thaws them. Printed, no ceiling:
    /// <see cref="BigFieldTests"/> holds the dearer field. Run it through tools/run-editmode-tests.ps1 -Platform PlayMode; the tear-down recalls the group.
    /// </summary>
    [Category("Performance")]
    [TestFixture(640, 480)]
    [TestFixture(1920, 1080)]
    public sealed class OutpostFramesTests
    {
        private const string OutpostKey = "outpost";
        private const float WaitSeconds = 30f;
        // As GameScenes enters a location: a quarter of the wait for the shipped delay.
        private const float FreezeTimeScale = 4f;
        // The most frames a switch set measures, and the frames after the fade it still does, as BigFieldTests.
        private const int SwitchCapacity = 3000;
        private const int SwitchFrames = 10;
        private const int SettleFrames = 60;
        // A short set: no ceiling hangs on it.
        private const int TickFrames = 100;

        private readonly GameScenes _game = new GameScenes();
        private readonly SceneTrips _scenes;
        private readonly int _width;
        private readonly int _height;
        private float _timeScale;
        private Camera? _camera;
        private Entity _group;
        private float? _zoomBefore;
        private WindChoice? _windBefore;

        public OutpostFramesTests(int width, int height)
        {
            _scenes = new SceneTrips(_game);
            _width = width;
            _height = height;
        }

        [SetUp]
        public void SetUp()
        {
            _timeScale = Time.timeScale;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            yield return _scenes.BackToSlotOne();
            if (_group != Entity.Null)
            {
                var watched = _game.Container.Resolve<WatchedLocation>();
                _game.Container.Resolve<ISimCommandSender>().RecallGroup(_group);
                _group = Entity.Null;
                yield return Until(() => watched.IsHub, "the group is recalled");
            }

            Time.timeScale = _timeScale;
            if (_windBefore is { } wind)
            {
                _game.SetWind(wind);
                _windBefore = null;
            }

            if (_zoomBefore is { } zoom)
            {
                _game.SetZoom(zoom);
                _zoomBefore = null;
            }

            if (_camera != null)
            {
                _camera.ResetAspect();
            }

            _camera = null;
        }

        /// <summary>A world of its own: play mode keeps one for the whole run, and an earlier test may have entered the outpost in it.</summary>
        [UnityTest]
        public IEnumerator Outpost_FirstEntryAndItsFrames_Printed()
        {
            yield return StartInVillage();
            // Of the world that goes now.
            _group = Entity.Null;
            _scenes.Begin();
            yield return _scenes.Leave();
            _scenes.App.Resolve<GameFlow>().Continue(1);
            yield return _scenes.UntilInGame();
            _group = _game.Container.Resolve<WatchedLocation>().Group;
            Assert.That(_group, Is.Not.EqualTo(Entity.Null), "the group is loaded");
            Assert.That(IsOutpostFrozen(out uint frozenTick), Is.True, "the outpost is frozen before its first entry");
            Assert.That(frozenTick, Is.Zero, "since the world began: nobody was there");
            yield return Measure("its first entry, frozen since the world began");
        }

        [UnityTest]
        public IEnumerator Outpost_ReturnAndItsFrames_Printed()
        {
            yield return StartInVillage();
            var watched = _game.Container.Resolve<WatchedLocation>();
            var sender = _game.Container.Resolve<ISimCommandSender>();
            sender.SendGroup(_group, new ContentId(OutpostKey));
            yield return Until(() => watched.IsLocation && watched.Id == new ContentId(OutpostKey), "the group is in the outpost");
            sender.RecallGroup(_group);
            yield return Until(() => watched.IsHub, "the group is recalled");
            yield return WaitForTheFreeze();
            Assert.That(IsOutpostFrozen(out uint frozenTick) && frozenTick > 0, Is.True, "it was entered before");
            yield return Measure("a return, frozen after the delay");
        }

        /// <summary>The group in the village, the game loaded and running at its own pace.</summary>
        private IEnumerator StartInVillage()
        {
            if (!_game.UsesScratchSave())
            {
                Assert.Ignore("Run through tools/run-editmode-tests.ps1 -Platform PlayMode, which keeps the real save untouched.");
            }

            yield return _game.Load();
            yield return _game.StartFresh();
            Time.timeScale = 1f;
            var watched = _game.Container.Resolve<WatchedLocation>();
            _group = watched.Group;
            _game.Container.Resolve<ISimCommandSender>().RecallGroup(_group);
            yield return Until(() => watched.IsHub, "the group is recalled");
        }

        /// <summary>Sped up: at the game's own pace the delay alone takes as long as a wait may. After a failure the tear-down puts the scale back.</summary>
        private IEnumerator WaitForTheFreeze()
        {
            Time.timeScale = FreezeTimeScale;
            yield return Until(() => IsOutpostFrozen(out _), "the outpost freezes after the delay");
            Time.timeScale = 1f;
        }

        private bool IsOutpostFrozen(out uint frozenTick)
        {
            var entities = _game.World.EntityManager;
            using var query = entities.CreateEntityQuery(ComponentType.ReadOnly<Location>());
            using var locations = query.ToEntityArray(Allocator.Temp);
            var outpost = locations.Single(location => entities.GetComponentData<Location>(location).DefinitionId == new ContentId(OutpostKey));
            frozenTick = entities.GetComponentData<LocationRest>(outpost).FrozenTick;
            return entities.IsComponentEnabled<Frozen>(outpost);
        }

        /// <summary>The switch from the village into the frozen outpost and the frames after it.</summary>
        private IEnumerator Measure(string visit)
        {
            var container = _game.Container;
            var watched = container.Resolve<WatchedLocation>();
            var sender = container.Resolve<ISimCommandSender>();
            var outpost = new ContentId(OutpostKey);
            _windBefore = _game.SetWind(WindChoice.Light);
            _zoomBefore = _game.SetZoom(container.Resolve<PresentationConfig>().MaxZoom);
            _camera = container.Resolve<PresentationScene>().Camera;
            _camera.aspect = (float)_width / _height;
            yield return _game.FadeEnd();

            using var entry = new RenderedFrames(_game, _camera, _width, _height, SwitchCapacity);
            using var frames = new RenderedFrames(_game, _camera, _width, _height, tickFrames: TickFrames);
            yield return Settle(entry);
            sender.SendGroup(_group, outpost);
            float deadline = Time.realtimeSinceStartup + WaitSeconds;
            var fade = container.Resolve<SwitchFade>();
            while ((!watched.IsLocation || fade.IsRunning) && Time.realtimeSinceStartup < deadline)
            {
                yield return entry.Next(true);
            }

            for (int frame = 0; frame < SwitchFrames; frame++)
            {
                yield return entry.Next(true);
            }

            Assert.That(watched.IsLocation && watched.Id == outpost, Is.True, "the group is in the outpost");

            yield return Settle(frames);
            while (frames.NeedsTickFrames())
            {
                yield return frames.Next(true);
            }

            int people = container.Resolve<NpcViews>().Visible.Count;
            Assert.That(people, Is.Positive, "its people are drawn");
            TestContext.WriteLine($"[Perf] the outpost, {visit}, rendered at {frames.Width}x{frames.Height} pixels, zoomed out to {container.Resolve<CameraRig>().CurrentZoom} (MaxZoom), the group in the camp with the AI on, {people} people and {container.Resolve<UnitViews>().Visible.Count} unit views: the switch into it from the village, worst of the {entry.FrameMs.Count} frames from the send to {SwitchFrames} frames after the fade {entry.FrameMs.Max():F2} ms ({entry.WorstFrameMarkers("Instantiate", "Pit.FieldCurtain.TakePicture", "Pit.MapSurroundings.Draw", "Pit.TuftMesh.Draw", "Pit.FlatDecor.Draw", "Pit.WaterSurface.Draw", "Pit.GroundBlend.Draw", "Pit.PropIndex.Build")}; {entry.WorstFrameSplit()}); then {frames.FrameMs.Count} frames: {frames.TickSplit()}; of it the camera render {frames.RenderReadings.Average:F2} ms (average), worst {frames.RenderReadings.Worst:F2} ms{frames.RenderReadings.Note}; {frames.Counters()}");
        }

        /// <summary>Unmeasured frames, until what was drawn anew is still.</summary>
        private IEnumerator Settle(RenderedFrames frames)
        {
            for (int frame = 0; frame < SettleFrames; frame++)
            {
                yield return frames.Next(false);
            }
        }

        private IEnumerator Until(Func<bool> isDone, string what)
        {
            float deadline = Time.realtimeSinceStartup + WaitSeconds;
            while (!isDone() && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(isDone(), Is.True, what);
        }
    }
}
