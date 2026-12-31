using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Commands;
using Pit.DevTools;
using Pit.Presentation;
using Pit.Presentation.Follow;
using Pit.Presentation.Map;
using Pit.Presentation.Settings;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.Sim.Navigation;
using Pit.Sim.Roster;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// The frame time of the shipped 200×200 field as it is played (Large maps Task 11), in a rendered play mode run: Quick
    /// start's hero fights in the rat zone by the entry with the AI on and every enemy aggressive, every zone of the field is full (its enemies stand
    /// across the whole map, most of them off screen), and the camera is zoomed out as far as a player can (MaxZoom). After
    /// the measured frames it recalls the watched group to the hub and sends it back with Quick start, and prints the
    /// frames of both watched-location switches (the field's map is destroyed and the village drawn, then the village
    /// destroyed and the field's map instantiated again, with the switch to the hub's split of the village's drawing); both
    /// switches have a ceiling. After the warm-up it measures frames until <see cref="RenderedFrames.TickFrames"/> of
    /// them hold a simulation tick and asserts on those (their average and p99). It runs at two screen sizes, the
    /// batchmode screen's 640×480 and 1920×1080 (16:9, whose orthographic camera shows more of the field's width): the
    /// camera's aspect is set to the size's for the test and reset in the tear-down. Run it through
    /// tools/run-editmode-tests.ps1 -Platform PlayMode (it renders, and keeps the real save untouched). Like the other
    /// PlayMode tests it starts the game itself whatever ran before, leaves the hero's group in the field and puts the zoom back.
    /// A second case has the camera and the group where the screen is fullest, the forest past the field's border on it; a third
    /// switches back into the field several times with the group standing in its dearest meadow.
    /// </summary>
    [Category("Performance")]
    [TestFixture(640, 480)]
    [TestFixture(1920, 1080)]
    public sealed class BigFieldTests
    {
        private const string FieldKey = "field";
        private const int WarmUpFrames = 120;
        // 60 frames a second, on average over the frames the simulation ticked in.
        internal const double FrameCeilingMs = 1000.0 / 60.0;
        // A loose bound on the p99 of the tick frames, at both screen sizes: about 1.5 times the worst measured p99 (15.6 ms
        // at 1920x1080 in the second of two runs, 2026-12-08; the first measured 10.4 and 11.3 ms; measurements.md).
        private const double TickFrameP99CeilingMs = 24.0;
        // The worst frame of the switch back into the field (its map instantiated; Yura accepted about 81 ms, 2026-12-08).
        // 120, not 100: the later fixture's entry measured about 98 ms in full PlayMode runs (controller ruling, 2026-12-08);
        // since the switch recorder sets are made after the measured frames (Review fixes Task 2) both entries measure 75 to
        // 81 ms (measurements.md). Yura confirmed 120 ms on 2026-12-08. 150 since the forest past the field's edges is drawn at the
        // entry too (121 and 134 ms, visual pass M3): Yura let it rise on 2026-12-22, "it isn't critical".
        private const double EntryCeilingMs = 150.0;
        // The worst frame of the switch to the hub, which draws the village (its map instantiated, its ground blended and its
        // props indexed; Plan 05 Task 16): 1.5 times the worst measured switch (32.01 ms at 1920x1080 in the full PlayMode run of
        // the M4 review fixes, 2026-12-13; measurements.md), rounded up.
        private const double HubEntryCeilingMs = 49.0;
        private const float EntrySeconds = 30f;
        // The most frames a switch set measures (the switch takes a few seconds; the set fails if it were slower than this).
        private const int SwitchCapacity = 3000;
        // The most frames the main set measures: about twice the worst count recorded (6884, measurements.md), so a faster frame never hits it.
        private const int MainCapacity = 14000;
        // Frames recorded after the fade into the new place: the map is built in its dark, and the work shows in the frame after the one doing it.
        private const int SwitchFrames = 10;
        // Single switches of one build differ by 7 to 8 ms (standard deviation, measurements.md), so the median of several is held.
        // The medians measured lie 6 to 8 ms under the ceiling, so red once: run again on a quiet PC. Red twice is the build's.
        private const int MeadowEntries = 9;
        // The most frames all of them measure, there and back, each with its fade (0.6 s): the village's take a few milliseconds.
        private const int MeadowEntriesCapacity = 14000;
        // Before each switch of these, so that the last one's work is over.
        private const int SettleFrames = 60;

        // Of the places measured, the one where the switch into the field took longest (measurements.md, living world M2).
        private readonly int2 _dearestMeadow = new int2(64, 84);
        private readonly GameScenes _game = new GameScenes();
        private readonly int _width;
        private readonly int _height;
        private float _timeScale;
        private Camera? _camera;
        // The zoom a test found, put back in the tear-down; null when it set none.
        private float? _zoomBefore;
        // The wind a test found, as the zoom.
        private WindChoice? _windBefore;
        // Gives the enemies back the temperaments a test took; null when it took none.
        private Action? _calmEnemies;
        // Puts the group back where a case took it from; null when none did.
        private Action? _restore;

        public BigFieldTests(int width, int height)
        {
            _width = width;
            _height = height;
        }

        [SetUp]
        public void SetUp()
        {
            _timeScale = Time.timeScale;
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = _timeScale;
            if (_windBefore is { } windBefore)
            {
                _game.SetWind(windBefore);
                _windBefore = null;
            }

            _calmEnemies?.Invoke();
            _calmEnemies = null;
            if (_zoomBefore is { } zoomBefore)
            {
                _game.SetZoom(zoomBefore);
                _zoomBefore = null;
            }

            _restore?.Invoke();
            _restore = null;
            if (_camera != null)
            {
                _camera.ResetAspect();
            }

            _camera = null;
        }

        [UnityTest]
        public IEnumerator BigField_WatchedGroupInRatZone_FrameUnderCeiling()
        {
            yield return StartZoomedOut();
            var entityManager = _game.World.EntityManager;
            var container = _game.Container;
            var watched = container.Resolve<WatchedLocation>();
            var quickStart = container.Resolve<QuickStart>();
            var rig = container.Resolve<CameraRig>();
            var units = container.Resolve<UnitViews>();
            int fieldIndex = watched.Index;
            using var frames = new RenderedFrames(_game, _camera!, _width, _height, MainCapacity);
            int fewestViews = int.MaxValue;
            int mostViews = 0;
            yield return _game.SettleMeadows();
            frames.CountFights(fieldIndex);
            for (int frame = 0; frame < WarmUpFrames || frames.NeedsTickFrames(); frame++)
            {
                yield return frames.Next(frame >= WarmUpFrames);
                if (frame >= WarmUpFrames)
                {
                    fewestViews = Mathf.Min(fewestViews, units.Visible.Count);
                    mostViews = Mathf.Max(mostViews, units.Visible.Count);
                }
            }

            Assert.That(watched.IsLocation && watched.Index == fieldIndex, Is.True, "the hero's group stayed in the field");
            Assert.That(container.Resolve<Selection>().Selected, Is.Not.EqualTo(Entity.Null), "the hero is alive and selected (nobody died)");
            frames.AssertFought();
            _game.AssertBarShown();
            int living = _game.Living(fieldIndex).Length;
            var map = container.Resolve<MapView>().Instance;
            Assert.That(map, Is.Not.Null, "the field's map is drawn");
            var size = watched.Size;

            // Made after the measured frames, so their recorders do not run during them; making one starts many profiler
            // recorders, which takes a frame of its own, so one unmeasured frame passes before the switches.
            using var switchOut = new RenderedFrames(_game, _camera!, _width, _height, SwitchCapacity);
            using var switchIn = new RenderedFrames(_game, _camera!, _width, _height, SwitchCapacity);
            yield return frames.Next(false);

            // The switches: recalled to the hub (the field's map destroyed), then sent back by Quick start (instantiated again).
            using var observedQuery = entityManager.CreateEntityQuery(ComponentType.ReadOnly<ObservedGroup>());
            container.Resolve<ISimCommandSender>().RecallGroup(observedQuery.GetSingleton<ObservedGroup>().Group);
            yield return SwitchFramesAfter(switchOut, () => !watched.IsLocation);
            Assert.That(watched.IsLocation, Is.False, "the recalled group is in the hub");
            quickStart.Start();
            yield return SwitchFramesAfter(switchIn, () => watched.IsLocation);
            Assert.That(watched.IsLocation, Is.True, "Quick start sent the group back to the field");

            var tickMs = frames.TickFrameMs();
            double tickAverage = tickMs.Average();
            double tickP99 = frames.P99Ms(tickMs);
            TestContext.WriteLine($"[Perf] big field rendered ({size.x}x{size.y} cells) at {frames.Width}x{frames.Height} pixels, the hero fighting in the rat zone by the entry with the AI on, {living} living units in the field ({fewestViews}-{mostViews} unit views), zoomed out to {rig.CurrentZoom} (MaxZoom), {frames.FrameMs.Count} frames: {frames.TickSplit()}; of it the camera render {frames.RenderReadings.Average:F2} ms (average), worst {frames.RenderReadings.Worst:F2} ms{frames.RenderReadings.Note}; {frames.Counters()}; {frames.CanvasTimes()}; switch to the hub (the field's map destroyed, the village drawn): worst of the {switchOut.FrameMs.Count} frames from the recall to {SwitchFrames} frames after the fade {switchOut.FrameMs.Max():F2} ms ({switchOut.WorstFrameMarkers("Instantiate", "Pit.FieldCurtain.TakePicture", "Pit.MapSurroundings.Draw", "Pit.TuftMesh.Draw", "Pit.FlatDecor.Draw", "Pit.MeadowStrips.Draw", "Pit.MeadowStrips.Build", "Pit.WaterSurface.Draw", "Pit.WaterSurface.Find", "Pit.WaterSurface.Bake", "Pit.WaterSurface.Mesh", "Pit.WaterSurface.Objects", "Pit.WaterSurface.Finish", "Pit.WaterSurface.Wait", "Pit.GroundTiles.Read", "Pit.GroundBlend.Draw", "Pit.GroundTiles.Write", "Pit.PropIndex.Build", "Pit.BuildingHover.Read", "Pit.HubWalkers.Sync", "Pit.WalkSpots.Build")}; {switchOut.WorstFrameSplit()}; over the switch {switchOut.MarkerTimes("Pit.HubWalkers.Sync", name => name == "Pit.HubWalkers.Sync")}, {switchOut.MarkerTimes("Pit.WalkSpots.Build", name => name == "Pit.WalkSpots.Build")}); switch back to the field (map instantiated): worst of the {switchIn.FrameMs.Count} frames from the send to {SwitchFrames} frames after the fade {switchIn.FrameMs.Max():F2} ms ({switchIn.WorstFrameMarkers("Instantiate", "Pit.FieldCurtain.TakePicture", "Pit.MapSurroundings.Draw", "Pit.TuftMesh.Draw", "Pit.FlatDecor.Draw", "Pit.MeadowStrips.Draw", "Pit.MeadowStrips.Build", "Pit.WaterSurface.Draw", "Pit.WaterSurface.Find", "Pit.WaterSurface.Bake", "Pit.WaterSurface.Mesh", "Pit.WaterSurface.Objects", "Pit.WaterSurface.Finish", "Pit.WaterSurface.Wait", "Pit.GroundTiles.Read", "Pit.GroundBlend.Draw", "Pit.GroundTiles.Write", "Pit.PropIndex.Build")}; {switchIn.WorstFrameGarbage()}; {switchIn.WorstFrameSplit()}); measured frames' {frames.WorstFrameSplit()}");
            Assert.That(tickAverage, Is.LessThan(FrameCeilingMs), "the average of the tick frames");
            Assert.That(tickP99, Is.LessThan(TickFrameP99CeilingMs), "the p99 of the tick frames");
            Assert.That(switchIn.FrameMs.Max(), Is.LessThan(EntryCeilingMs), "the worst frame of the switch back into the field");
            Assert.That(switchOut.FrameMs.Max(), Is.LessThan(HubEntryCeilingMs), "the worst frame of the switch to the hub");
        }

        /// <summary>
        /// The field's fullest screen as it is played (visual pass M3), by its border: the watched group stands there with the AI
        /// on, and the camera, at MaxZoom, over the cell whose screen shows the most Walls, Decor and props past the map, of all
        /// it may stand over (<see cref="BorderScenery.FullestCell"/>). Under the field's own <see cref="FrameCeilingMs"/>; the p99 is only printed.
        /// The group goes back to where it was.
        /// </summary>
        [UnityTest]
        public IEnumerator BigField_FullestBorder_FrameUnderCeiling()
        {
            yield return StartZoomedOut();
            var container = _game.Container;
            var watched = container.Resolve<WatchedLocation>();
            var rig = container.Resolve<CameraRig>();
            var drawn = container.Resolve<MapView>().Instance;
            Assert.That(drawn, Is.Not.Null, "the field's map is drawn");
            var view = new MapScreen(container.Resolve<PresentationScene>(), container.Resolve<PresentationConfig>(), container.Resolve<IsoProjection>(), rig);
            using var frames = new RenderedFrames(_game, _camera!, _width, _height, MainCapacity);
            yield return view.Settle(() => frames.Next(false));

            var offsets = view.CellOffsets();
            var border = new BorderScenery(drawn!, _game.Outline(), watched.Size, _game.Tufts());
            var middle = border.FullestCell(offsets);
            int fieldIndex = watched.Index;
            StandGroupBy(watched.Group, _game.NavGrid(_game.FindLocation(fieldIndex)), middle);
            view.LookAt((float2)middle + 0.5f);
            yield return view.Settle(() => frames.Next(false));
            Assert.That(view.MiddleCell, Is.EqualTo(middle), "the camera is over the chosen cell");
            yield return _game.SettleMeadows();

            for (int frame = 0; frame < WarmUpFrames || frames.NeedsTickFrames(); frame++)
            {
                yield return frames.Next(frame >= WarmUpFrames);
            }

            var tickMs = frames.TickFrameMs();
            double tickAverage = tickMs.Average();
            var fade = container.Resolve<PropFade>();
            TestContext.WriteLine($"[Perf] big field's border rendered at {frames.Width}x{frames.Height} pixels, zoomed out to {rig.CurrentZoom} (MaxZoom) over {middle}, the group standing there with the AI on: {offsets.Count} cells on screen with {border.CountOver(middle, offsets)}; {_game.Living(fieldIndex).Length} living units in the field ({container.Resolve<UnitViews>().Visible.Count} unit views), {fade.FadedCount} props see-through; {frames.FrameMs.Count} frames: {frames.TickSplit()}; of it the camera render {frames.RenderReadings.Average:F2} ms (average), worst {frames.RenderReadings.Worst:F2} ms{frames.RenderReadings.Note} ({DrawTimes(frames)}); {frames.Counters()}; {frames.CanvasTimes()}; measured frames' {frames.WorstFrameSplit()}");
            Assert.That(watched.IsLocation && watched.Index == fieldIndex, Is.True, "the group stayed in the field");
            Assert.That(view.MiddleCell, Is.EqualTo(middle), "the camera stayed over the chosen cell");
            var members = Members(watched.Group);
            Assert.That(members, Is.Not.Empty, "the group is alive");
            foreach (var member in members)
            {
                Assert.That(view.Shows(LocalPosition(member)), Is.True, "the group stayed on the screen");
            }

            Assert.That(tickAverage, Is.LessThan(FrameCeilingMs), "the average of the tick frames");
        }

        /// <summary>
        /// The switch from the hub back into the field with the group standing in the meadow that makes it dearest, nobody deciding
        /// anything. The median of the switches' worst frames is under the field's own <see cref="EntryCeilingMs"/>; every one and
        /// the worst are printed. The group goes back to where it was.
        /// </summary>
        [UnityTest]
        public IEnumerator BigField_EntryIntoTheDearestMeadow_MedianUnderCeiling()
        {
            yield return StartZoomedOut();
            var container = _game.Container;
            var watched = container.Resolve<WatchedLocation>();
            var sender = container.Resolve<ISimCommandSender>();
            var group = watched.Group;
            StandGroupBy(group, _game.NavGrid(_game.FindLocation(watched.Index)), _dearestMeadow);
            var standBack = _restore;
            _restore = () =>
            {
                standBack?.Invoke();
                _game.SetDecisions(true);
            };
            _game.SetDecisions(false);
            container.Resolve<CameraRig>().Follow();
            // One set for all switches: a new one before each would make garbage that play doesn't, collected within the switch.
            using var frames = new RenderedFrames(_game, _camera!, _width, _height, MeadowEntriesCapacity);
            var entries = new List<double>();
            for (int entry = 0; entry < MeadowEntries; entry++)
            {
                yield return Settle(frames);
                sender.ObserveGroup(Entity.Null);
                yield return SwitchFramesAfter(frames, () => !watched.IsLocation);
                Assert.That(watched.IsLocation, Is.False, "the hub is watched");
                yield return Settle(frames);
                int before = frames.FrameMs.Count;
                sender.ObserveGroup(group);
                yield return SwitchFramesAfter(frames, () => watched.IsLocation);
                Assert.That(watched.IsLocation, Is.True, "the field is watched");
                entries.Add(frames.FrameMs.Skip(before).Max());
            }

            double median = entries.OrderBy(ms => ms).ElementAt(entries.Count / 2);
            TestContext.WriteLine($"[Perf] the switch into the field at {frames.Width}x{frames.Height} pixels, the group standing by {_dearestMeadow}, zoomed out to {container.Resolve<CameraRig>().CurrentZoom} (MaxZoom): the worst frames of {entries.Count} switches {string.Join(", ", entries.Select(ms => ms.ToString("F2")))} ms, median {median:F2}, mean {entries.Average():F2}, worst {entries.Max():F2} ms; the worst one's {frames.WorstFrameMarkers("Instantiate", "Pit.FieldCurtain.TakePicture", "Pit.MapSurroundings.Draw", "Pit.TuftMesh.Draw", "Pit.FlatDecor.Draw", "Pit.MeadowStrips.Draw", "Pit.MeadowStrips.Build", "Pit.WaterSurface.Draw", "Pit.WaterSurface.Find", "Pit.WaterSurface.Bake", "Pit.WaterSurface.Mesh", "Pit.WaterSurface.Objects", "Pit.WaterSurface.Finish", "Pit.WaterSurface.Wait", "Pit.GroundTiles.Read", "Pit.GroundBlend.Draw", "Pit.GroundTiles.Write", "Pit.PropIndex.Build", "GC.Collect")}; {frames.WorstFrameGarbage()}; {frames.WorstFrameSplit()}");
            Assert.That(median, Is.LessThan(EntryCeilingMs), "the median of the switches' worst frames");
        }

        /// <summary>The game with the watched group alive in the field, at its normal speed, the camera at the test's aspect and MaxZoom.</summary>
        private IEnumerator StartZoomedOut()
        {
            if (!_game.UsesScratchSave())
            {
                Assert.Ignore("Run through tools/run-editmode-tests.ps1 -Platform PlayMode, which keeps the real save untouched.");
            }

            yield return _game.Load();
            var container = _game.Container;
            yield return _game.StartFresh();
            _windBefore = _game.SetWind(WindChoice.Light);
            _calmEnemies = _game.MakeEnemiesAggressive();
            Time.timeScale = 1f;
            var location = _game.FindLocation(container.Resolve<WatchedLocation>().Index);
            Assert.That(location.DefinitionId, Is.EqualTo(new ContentId(FieldKey)), "the watched location is the field");

            _zoomBefore = _game.SetZoom(container.Resolve<PresentationConfig>().MaxZoom);
            _camera = container.Resolve<PresentationScene>().Camera;
            _camera.aspect = (float)_width / _height;
        }

        /// <summary>The group's living members on the walkable cell nearest to one; the tear-down puts them back, the camera following.</summary>
        private void StandGroupBy(Entity group, NavGridView grid, int2 cell)
        {
            Assert.That(grid.TryFindWalkableCellNear(cell, out var place), Is.True, "a walkable cell by the border");
            var entityManager = _game.World.EntityManager;
            var rig = _game.Container.Resolve<CameraRig>();
            var before = Members(group).ToDictionary(member => member, member => entityManager.GetComponentData<LocalTransform>(member).Position.xy);
            _restore = () =>
            {
                foreach (var member in before.Where(member => entityManager.HasComponent<LocalTransform>(member.Key)))
                {
                    _game.Stand(member.Key, member.Value);
                }

                rig.Follow();
            };
            foreach (var member in before.Keys)
            {
                _game.Stand(member, grid.ToWorld(place));
            }
        }

        private List<Entity> Members(Entity group)
        {
            var entityManager = _game.World.EntityManager;
            return _game.Living(_game.Container.Resolve<WatchedLocation>().Index)
                .Where(unit => entityManager.HasComponent<GroupMember>(unit) && entityManager.GetComponentData<GroupMember>(unit).Group == group)
                .ToList();
        }

        /// <summary>
        /// The time of drawing the tilemaps (the props with the ground: they share their markers) and the meshes (the edge's
        /// darkness, and the texts on the field), where the profiler counts it; 0.00 when the pipeline draws them past a marker.
        /// </summary>
        private string DrawTimes(RenderedFrames frames)
        {
            return $"{frames.MarkerTimes("the tilemaps", name => name == "TilemapRenderer.Render")}; {frames.MarkerTimes("the tilemaps' jobs, all threads", name => name.StartsWith("TilemapRenderer.") && name.EndsWith("Job"))}; {frames.MarkerTimes("the meshes, the shade among them", name => name == "MeshRenderer.Render")}";
        }

        private float2 LocalPosition(Entity unit)
        {
            return _game.World.EntityManager.GetComponentData<LocalTransform>(unit).Position.xy - _game.Container.Resolve<WatchedLocation>().Origin;
        }

        /// <summary>Unmeasured frames, until what was switched is drawn and still.</summary>
        private IEnumerator Settle(RenderedFrames frames)
        {
            for (int frame = 0; frame < SettleFrames; frame++)
            {
                yield return frames.Next(false);
            }
        }

        /// <summary>Measures the frames until <paramref name="isSwitched"/> and the end of the fade (or the real-time limit), and <see cref="SwitchFrames"/> more.</summary>
        private IEnumerator SwitchFramesAfter(RenderedFrames frames, Func<bool> isSwitched)
        {
            float deadline = Time.realtimeSinceStartup + EntrySeconds;
            var fade = _game.Container.Resolve<SwitchFade>();
            while ((!isSwitched() || fade.IsRunning) && Time.realtimeSinceStartup < deadline)
            {
                yield return frames.Next(true);
            }

            for (int frame = 0; frame < SwitchFrames; frame++)
            {
                yield return frames.Next(true);
            }
        }
    }
}
