using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using Pit.Commands;
using Pit.Presentation;
using Pit.Presentation.Follow;
using Pit.Presentation.Map;
using Pit.Presentation.Settings;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Unity.Entities;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// What drawing the outpost costs: the worst frame of the switch into it from the village, then a short set of frames with the
    /// group in the camp among its people, the AI on, the camera at MaxZoom. Printed, no ceiling: <see cref="BigFieldTests"/>
    /// holds the dearer field. Run it through tools/run-editmode-tests.ps1 -Platform PlayMode; the tear-down recalls the group.
    /// </summary>
    [Category("Performance")]
    [TestFixture(640, 480)]
    [TestFixture(1920, 1080)]
    public sealed class OutpostFramesTests
    {
        private const string OutpostKey = "outpost";
        private const float WaitSeconds = 30f;
        // The most frames a switch set measures, and the frames after the fade it still does, as BigFieldTests.
        private const int SwitchCapacity = 3000;
        private const int SwitchFrames = 10;
        private const int SettleFrames = 60;
        // A short set: no ceiling hangs on it.
        private const int TickFrames = 100;

        private readonly GameScenes _game = new GameScenes();
        private readonly int _width;
        private readonly int _height;
        private float _timeScale;
        private Camera? _camera;
        private Entity _group;
        private float? _zoomBefore;
        private WindChoice? _windBefore;

        public OutpostFramesTests(int width, int height)
        {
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

        [UnityTest]
        public IEnumerator Outpost_EntryAndItsFrames_Printed()
        {
            if (!_game.UsesScratchSave())
            {
                Assert.Ignore("Run through tools/run-editmode-tests.ps1 -Platform PlayMode, which keeps the real save untouched.");
            }

            yield return _game.Load();
            yield return _game.StartFresh();
            var container = _game.Container;
            var watched = container.Resolve<WatchedLocation>();
            var sender = container.Resolve<ISimCommandSender>();
            var outpost = new ContentId(OutpostKey);
            _windBefore = _game.SetWind(WindChoice.Light);
            Time.timeScale = 1f;
            _zoomBefore = _game.SetZoom(container.Resolve<PresentationConfig>().MaxZoom);
            _camera = container.Resolve<PresentationScene>().Camera;
            _camera.aspect = (float)_width / _height;
            _group = watched.Group;
            sender.RecallGroup(_group);
            yield return Until(() => watched.IsHub, "the group is recalled");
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
            TestContext.WriteLine($"[Perf] the outpost rendered at {frames.Width}x{frames.Height} pixels, zoomed out to {container.Resolve<CameraRig>().CurrentZoom} (MaxZoom), the group in the camp with the AI on, {people} people and {container.Resolve<UnitViews>().Visible.Count} unit views: the switch into it from the village, worst of the {entry.FrameMs.Count} frames from the send to {SwitchFrames} frames after the fade {entry.FrameMs.Max():F2} ms ({entry.WorstFrameMarkers("Instantiate", "Pit.FieldCurtain.TakePicture", "Pit.MapSurroundings.Draw", "Pit.TuftMesh.Draw", "Pit.FlatDecor.Draw", "Pit.WaterSurface.Draw", "Pit.GroundBlend.Draw", "Pit.PropIndex.Build")}; {entry.WorstFrameSplit()}); then {frames.FrameMs.Count} frames: {frames.TickSplit()}; of it the camera render {frames.RenderReadings.Average:F2} ms (average), worst {frames.RenderReadings.Worst:F2} ms{frames.RenderReadings.Note}; {frames.Counters()}");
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
