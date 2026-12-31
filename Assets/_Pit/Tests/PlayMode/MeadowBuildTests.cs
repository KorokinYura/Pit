using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Map;
using Pit.Sim.Content;
using Pit.Tests.Timing;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.Tilemaps;
using VContainer;
using Object = UnityEngine.Object;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// What the field's meadows and the fields' wheat cost when they are made: on entry, where the map is searched for them, when their bands are built, and in
    /// the first frame drawn after it, where the strips it shows go to the graphics card. Printed only. The copy of the
    /// map lies over the one the game draws, so a frame's own time isn't the game's: compare it with the steady one beside it.
    /// </summary>
    [Category("Performance")]
    public sealed class MeadowBuildTests
    {
        private const string FieldKey = "field";
        private const string FieldsKey = "fields";
        private const int Width = 1920;
        private const int Height = 1080;
        private const int Rounds = 20;
        private const int ViewRounds = 5;
        private const int StepFrames = 24;
        // More than it takes to build ahead all that lies near any place, a few bands at a time.
        private const int SettleSyncs = 1000;
        // The pan over a meadow: as fast as a character walks, at 60 frames a second, one in six with a tick.
        private const float PanCellsPerSecond = 4f;
        // On both axes at once: straight up the screen.
        private const float PanStep = PanCellsPerSecond / 60f / 1.4142f;
        private const int PanTickFrames = 6;
        // A wheel turned fast: the next notch comes before all is built.
        private const int NotchFrames = 4;
        private const float CameraDistance = 10f;

        // Where a group's arrival built the most cells of meadow at once while whole meadows were built, by their boxes on a 16:9 screen:
        // at MaxZoom and at DefaultZoom. Kept, so that times compare.
        private readonly Vector3Int _mostBuiltFar = new Vector3Int(64, 84, 0);
        private readonly Vector3Int _mostBuiltNear = new Vector3Int(100, 148, 0);
        private readonly GameScenes _game = new GameScenes();
        private readonly MeadowPainter _painter = new MeadowPainter();
        private readonly List<Object> _created = new List<Object>();
        private readonly MeasuredTime _measured = new MeasuredTime();
        // Every measured frame by what it followed.
        private readonly Dictionary<string, List<Step>> _steps = new Dictionary<string, List<Step>>();
        private PresentationConfig _config = null!;
        private PresentationScene _scene = null!;
        private MeadowStrips? _strips;
        private RenderTexture _target = null!;
        private LocationAsset _location = null!;
        // The cells of each of the painted map's meadows, those that touch.
        private List<List<Vector3Int>> _meadows = null!;

        [TearDown]
        public void TearDown()
        {
            _measured.Dispose();
            _strips?.Clear();
            _strips = null;
            foreach (var created in _created)
            {
                Object.Destroy(created);
            }

            _created.Clear();
            _steps.Clear();
        }

        /// <summary>
        /// The bands on a screen over each meadow, one after the other, in the near height, the dearer one: it has twice the strips.
        /// What the screen shows of others is built with it, so a meadow seen before has few bands left: the strips built are printed too.
        /// </summary>
        [UnityTest]
        public IEnumerator FieldMeadows_Build_Printed()
        {
            yield return SetUpScene(FieldKey);
            // The largest meadow whole, still in the near strips.
            float viewZoom = _config.GrassWideZoom - 0.5f * _config.ZoomStep;
            var drawMs = new List<double>();
            var buildMs = new List<double[]>();
            var uploadMs = new List<double[]>();
            // How many strips each build made, the same in every round.
            var built = new List<int>();
            int stripCount = 0;
            // The first round compiles the jobs and is not counted.
            for (int round = 0; round <= Rounds; round++)
            {
                var map = CreateMap();
                yield return null;

                double draw = Time(() => _strips!.Draw(map));
                var root = map.transform.Find("Meadows");
                var builds = new List<double>();
                var uploads = new List<double>();
                built.Clear();
                foreach (var cells in _meadows)
                {
                    LookAt(map.Decor.GetCellCenterWorld(cells[cells.Count / 2]), viewZoom);
                    // The ground there is drawn before, so the next frame has only the grass more.
                    Render();
                    int before = CountStrips(root);
                    builds.Add(Time(() => _strips!.Sync(false)));
                    built.Add(CountStrips(root) - before);
                    double first = Time(Render);
                    uploads.Add(first - Time(Render));
                }

                Assert.That(root.childCount, Is.EqualTo(_meadows.Count), "every meadow has strips");

                if (round > 0)
                {
                    drawMs.Add(draw);
                    buildMs.Add(builds.ToArray());
                    uploadMs.Add(uploads.ToArray());
                }

                // Those of the near height: a Sync that finds nothing missing on the screen may build some of the other one ahead, hidden.
                stripCount = root.GetComponentsInChildren<MeshRenderer>().Length;
                _strips!.Clear();
                Object.Destroy(map.gameObject);
                yield return null;
            }

            var each = Medians(buildMs);
            var eachUpload = Medians(uploadMs);
            int dearest = each.IndexOf(each.Max());
            TestContext.WriteLine($"[Perf] the field's {_meadows.Count} meadows, {_meadows.Sum(cells => cells.Count)} cells, {stripCount} near strips built, medians of {Rounds} rounds: found on entry in {Median(drawMs):F2} ms (worst {drawMs.Max():F2}); the bands on a screen at zoom {viewZoom} over each built, and the first frame drawn with them longer than the next: {string.Join(", ", _meadows.Select((cells, i) => $"{Name(cells)} {built[i]} strips {each[i]:F2} and {eachUpload[i]:F2} ms"))}; the dearest, {Name(_meadows[dearest])}, {each[dearest]:F2} ms (worst {buildMs.Max(builds => builds.Max()):F2}) and {eachUpload[dearest]:F2} ms (worst {uploadMs.Max(uploads => uploads.Max()):F2})");
        }

        /// <summary>
        /// The frames in which meadows come into view as they do in play: the field entered at the default and at the farthest zoom, at
        /// its entry and at the place of each zoom where the most grass is built at once, every
        /// notch of the zoom out over the entry and each meadow, and the switch between the band heights over the largest meadow,
        /// first with the other height not built yet, then with both.
        /// </summary>
        [UnityTest]
        public IEnumerator FieldMeadows_ComeIntoView_Printed()
        {
            yield return SetUpScene(FieldKey);
            for (int round = 0; round <= ViewRounds; round++)
            {
                if (round == 1)
                {
                    // The first round compiled the jobs.
                    _steps.Clear();
                }

                var map = CreateMap();
                var places = _meadows.Select(cells => map.Decor.GetCellCenterWorld(cells[cells.Count / 2])).Prepend(EntryOf(map)).ToList();
                foreach (float zoom in new[] { _config.DefaultZoom, _config.MaxZoom })
                {
                    yield return DrawAnew(map);
                    yield return Watch($"the field entered at zoom {zoom}", places[0], zoom, StepFrames, true);
                }

                foreach (var (cell, zoom) in new[] { (_mostBuiltFar, _config.MaxZoom), (_mostBuiltNear, _config.DefaultZoom) })
                {
                    yield return DrawAnew(map);
                    yield return Watch($"the field entered over ({cell.x}, {cell.y}) at zoom {zoom}", map.Decor.GetCellCenterWorld(cell), zoom, StepFrames, true);
                }

                for (int i = 0; i < places.Count; i++)
                {
                    yield return DrawAnew(map);
                    yield return Watch("settling", places[i], _config.MinZoom, StepFrames, true);
                    for (float zoom = _config.MinZoom + _config.ZoomStep; zoom <= _config.MaxZoom; zoom += _config.ZoomStep)
                    {
                        yield return Watch($"notch out to {zoom} over {(i == 0 ? "the entry" : $"meadow {i}")}", places[i], zoom, NotchFrames);
                    }
                }

                var largest = places[1 + _meadows.IndexOf(_meadows.OrderByDescending(cells => cells.Count).First())];
                yield return WatchTheSwitches(map, largest);
                _strips!.Clear();
                Object.Destroy(map.gameObject);
                yield return null;
            }

            Assert.That(_steps.Values.Sum(steps => steps.Sum(step => step.BuildMs.Sum())), Is.GreaterThan(0.0));
            PrintSteps();
            var notches = _steps.Where(step => step.Key.StartsWith("notch")).ToList();
            // Over the notch's own cheapest frame: the farther out, the dearer every frame is.
            var worst = notches.OrderByDescending(notch => Median(notch.Value.Select(step => step.WorstOverCheapestMs))).First();
            TestContext.WriteLine($"[Perf] the worst of {notches.Count} notches out, {Median(worst.Value.Select(step => step.WorstOverCheapestMs)):F2} ms over its cheapest frame: {Describe(worst.Key, worst.Value)}");
        }

        /// <summary>
        /// The camera goes over the largest meadow as fast as a character walks, up the screen, at the default and at the farthest
        /// zoom: what the strips take in the worst frame, the garbage they make, and in how many frames a band had come into
        /// sight before it was built ahead.
        /// </summary>
        [UnityTest]
        public IEnumerator LargestMeadow_PannedOver_Printed()
        {
            yield return SetUpScene(FieldKey);
            yield return PanOver(_meadows.OrderByDescending(meadow => meadow.Count).First(), "the largest meadow");
        }

        /// <summary>
        /// The fields' largest piece of wheat as it comes into view: the fields entered at the default and at the farthest zoom, at
        /// their entry and with the group in the wheat, the switch between the band heights over it, and the pan of
        /// <see cref="LargestMeadow_PannedOver_Printed"/>. The fields' tall grass is found and drawn with it, as in play.
        /// </summary>
        [UnityTest]
        public IEnumerator FieldsWheat_ComesIntoView_Printed()
        {
            yield return SetUpScene(FieldsKey);
            var sown = _meadows.Where(IsSown).ToList();
            Assert.That(sown, Is.Not.Empty, "precondition: the fields have wheat");
            var wheat = sown.OrderByDescending(cells => cells.Count).First();
            var drawMs = new List<double>();
            for (int round = 0; round <= ViewRounds; round++)
            {
                if (round == 1)
                {
                    // The first round compiled the jobs.
                    _steps.Clear();
                    drawMs.Clear();
                }

                var map = CreateMap();
                yield return null;

                drawMs.Add(Time(() => _strips!.Draw(map)));
                var place = map.Decor.GetCellCenterWorld(wheat[wheat.Count / 2]);
                foreach (float zoom in new[] { _config.DefaultZoom, _config.MaxZoom })
                {
                    yield return DrawAnew(map);
                    yield return Watch($"the fields entered at zoom {zoom}", EntryOf(map), zoom, StepFrames, true);
                    yield return DrawAnew(map);
                    yield return Watch($"the fields entered in the wheat at zoom {zoom}", place, zoom, StepFrames, true);
                    Assert.That(HasStripOver(map, place), Is.True, "the wheat was built");
                }

                yield return WatchTheSwitches(map, place);
                _strips!.Clear();
                Object.Destroy(map.gameObject);
                yield return null;
            }

            TestContext.WriteLine($"[Perf] the fields' wheat, {sown.Count} pieces of {sown.Sum(cells => cells.Count)} cells, beside {_meadows.Count - sown.Count} meadows of {_meadows.Sum(cells => cells.Count) - sown.Sum(cells => cells.Count)}, all found on entry in {Median(drawMs):F2} ms (worst {drawMs.Max():F2}), median of {ViewRounds} rounds; the largest piece, {Name(wheat)}, is looked at");
            PrintSteps();
            yield return PanOver(wheat, "the fields' wheat");
        }

        /// <summary>The switch between the band heights over a place: with the other height not built yet, back, and with both.</summary>
        private IEnumerator WatchTheSwitches(LocationMap map, Vector3 place)
        {
            float near = _config.GrassWideZoom - _config.ZoomStep;
            yield return DrawAnew(map);
            yield return Watch("settling", place, near, 1);
            yield return Watch("the first switch to the wide strips", place, _config.GrassWideZoom, StepFrames, true);
            yield return Watch("the switch back", place, near, StepFrames, true);
            yield return Watch("the repeated switch", place, _config.GrassWideZoom, StepFrames, true);
        }

        private void PrintSteps()
        {
            foreach (var (label, steps) in _steps.Where(step => step.Key.StartsWith("the ")))
            {
                TestContext.WriteLine($"[Perf] {Describe(label, steps)}");
            }
        }

        /// <summary>The pan over the meadow of these cells, printed for each zoom.</summary>
        private IEnumerator PanOver(List<Vector3Int> cells, string name)
        {
            foreach (float zoom in new[] { _config.DefaultZoom, _config.MaxZoom })
            {
                var map = CreateMap();
                yield return null;

                _strips!.Draw(map);
                // Along x = y, from a screen before the meadow to its far end.
                var middle = cells[cells.Count / 2];
                int half = cells.Max(cell => Math.Abs(cell.x + cell.y - middle.x - middle.y)) / 2 + 1;
                var step = map.Decor.GetCellCenterWorld(middle + new Vector3Int(1, 1, 0)) - map.Decor.GetCellCenterWorld(middle);
                float before = half + 2f * zoom / step.y;
                var from = map.Decor.GetCellCenterWorld(middle) - before * step;
                LookAt(from, zoom);
                SettleStrips();
                yield return null;

                float way = before + half;
                int frames = 0;
                var known = new HashSet<MeshRenderer>(StripsOf(map));
                int late = 0;
                for (int frame = 0; frame * PanStep < way; frame++, frames++)
                {
                    // The target goes first and the camera last, as in the game.
                    var place = from + frame * PanStep * step;
                    _scene.CameraTarget.position = place;
                    _strips!.Sync(frame % PanTickFrames == 0);
                    LookAt(place, zoom);
                    var planes = GeometryUtility.CalculateFrustumPlanes(_scene.Camera);
                    var built = StripsOf(map).Where(known.Add).ToList();
                    late += built.Any(strip => strip.gameObject.activeInHierarchy && GeometryUtility.TestPlanesAABB(planes, strip.bounds)) ? 1 : 0;
                }

                // Once more, timed, with nothing else in the frames: the counting above takes time and makes garbage of its own.
                _strips.Clear();
                yield return DrawAnew(map);
                LookAt(from, zoom);
                SettleStrips();
                var buildMs = new List<double>(frames);
                var garbage = new List<long>(frames);
                using (var allocated = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame"))
                {
                    yield return null;
                    for (int frame = 0; frame < frames; frame++)
                    {
                        var place = from + frame * PanStep * step;
                        _scene.CameraTarget.position = place;
                        long start = Stopwatch.GetTimestamp();
                        _strips.Sync(frame % PanTickFrames == 0);
                        buildMs.Add((Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency);
                        _measured.Add(buildMs[^1]);
                        LookAt(place, zoom);
                        yield return null;
                        // The frame that has ended.
                        garbage.Add(allocated.LastValue);
                    }
                }

                // What the game and the test runner make in every frame.
                long others = garbage.Min();
                TestContext.WriteLine($"[Perf] a pan over {name}, {Name(cells)}, at zoom {zoom}, {PanCellsPerSecond} cells a second: {buildMs.Count} frames, {buildMs.Count(ms => ms > 0.05)} of them building; the strips' part {buildMs.Average():F3} ms on average, worst {buildMs.Max():F2} ms; a band already in sight built in {late} frames; garbage over the cheapest frame's {others / 1024.0:F1} KB: {garbage.Average(bytes => bytes - others) / 1024.0:F1} KB on average, worst {(garbage.Max() - others) / 1024.0:F1} KB");
                Assert.That(HasStripOver(map, map.Decor.GetCellCenterWorld(middle)), Is.True, "the pan went over the meadow");
                _strips.Clear();
                Object.Destroy(map.gameObject);
                yield return null;
            }
        }

        private MeshRenderer[] StripsOf(LocationMap map)
        {
            return map.GetComponentsInChildren<MeshRenderer>(true).Where(renderer => renderer.name == "Strip").ToArray();
        }

        /// <summary>A strip of what grows at this place is built, shown or not; the map may have others.</summary>
        private bool HasStripOver(LocationMap map, Vector2 place)
        {
            return StripsOf(map).Any(strip => strip.bounds.Contains(new Vector3(place.x, place.y, strip.bounds.center.z)));
        }

        /// <summary>Builds all that is near the camera, whatever it takes.</summary>
        private void SettleStrips()
        {
            int syncs = 0;
            do
            {
                _strips!.Sync(false);
                syncs++;
            }
            while (!_strips.IsSettled && syncs < SettleSyncs);
            Assert.That(_strips.IsSettled, Is.True, "all near the camera is built");
        }

        private IEnumerator SetUpScene(string location)
        {
            yield return _game.Load();
            Assert.That(_game.Container.Resolve<ContentAssetIndex>().TryGetLocation(new ContentId(location), out var asset), Is.True);
            _location = asset!;
            _config = _game.Container.Resolve<PresentationConfig>();
            _scene = _painter.CreateScene(_config.DefaultZoom);
            _created.Add(_scene.gameObject);
            _scene.Camera.aspect = (float)Width / Height;
            _target = new RenderTexture(Width, Height, 24);
            _created.Add(_target);
            _meadows = FindMeadows(_location.Map!);
            _strips = _painter.CreateStrips(_config, _scene, _game.Container.Resolve<Wind>());
        }

        /// <summary>Where a group arrives on a copy of the location's map.</summary>
        private Vector3 EntryOf(LocationMap map)
        {
            var entry = _location.EntryPosition;
            return map.Decor.GetCellCenterWorld(new Vector3Int((int)entry.x, (int)entry.y, 0));
        }

        private bool IsSown(List<Vector3Int> cells) => _location.Map!.Decor.GetTile(cells[0]) is MapTile { IsSown: true };

        /// <summary>The location's map as it is shipped, its meadows not drawn yet.</summary>
        private LocationMap CreateMap()
        {
            var map = Object.Instantiate(_location.Map!);
            _created.Add(map.gameObject);
            return map;
        }

        /// <summary>The meadows on a map drawn before, none of them built.</summary>
        private IEnumerator DrawAnew(LocationMap map)
        {
            _strips!.Clear();
            var before = map.transform.Find("Meadows");
            if (before != null)
            {
                Object.Destroy(before.gameObject);
            }

            // Drawing took them off the map.
            var painted = _location.Map!.Decor;
            foreach (var cell in _meadows.SelectMany(cells => cells))
            {
                map.Decor.SetTile(cell, painted.GetTile(cell));
            }

            yield return null;
            _strips.Draw(map);
        }

        /// <summary>As the game finds them, each one's cells row by row; a sown field is one too.</summary>
        private List<List<Vector3Int>> FindMeadows(LocationMap painted)
        {
            var found = new List<Meadow>();
            new MeadowFinder(_config, _scene).Find(painted, found, new List<Vector3Int>(), new List<Vector3Int>(), new List<TileBase>());
            var meadows = found.Select(CellsOf).ToList();
            Assert.That(meadows, Is.Not.Empty, "the map has meadows");
            return meadows;
        }

        private List<Vector3Int> CellsOf(Meadow meadow)
        {
            var cells = new List<Vector3Int>();
            for (int i = 0; i < meadow.Cells.Length; i++)
            {
                if (meadow.Cells[i].Kind is MeadowCellKind.Low or MeadowCellKind.High)
                {
                    cells.Add(new Vector3Int(meadow.Start.x + i % meadow.Size.x, meadow.Start.y + i / meadow.Size.x, 0));
                }
            }

            return cells;
        }

        /// <summary>
        /// Some frames of the camera over a place, as the game has them: the meadows, then the picture. When it settles, all that is
        /// still built ahead there is built before the last one, untimed, so that one is a steady frame.
        /// </summary>
        private IEnumerator Watch(string label, Vector3 place, float zoom, int frames, bool settles = false)
        {
            LookAt(place, zoom);
            var step = new Step();
            for (int frame = 0; frame < frames; frame++)
            {
                if (settles && frame == frames - 1)
                {
                    SettleStrips();
                    // The frame that did this isn't one of those timed.
                    yield return null;
                }

                step.BuildMs.Add(Time(() => _strips!.Sync(false)));
                step.RenderMs.Add(Time(Render));
                yield return null;
                step.FrameMs.Add(UnityEngine.Time.unscaledDeltaTime * 1000.0);
            }

            if (!_steps.TryGetValue(label, out var steps))
            {
                _steps.Add(label, steps = new List<Step>());
            }

            steps.Add(step);
        }

        private void LookAt(Vector3 place, float zoom)
        {
            _scene.CameraTarget.position = place;
            _scene.Camera.transform.position = place + CameraDistance * Vector3.back;
            _scene.Camera.orthographicSize = zoom;
            _scene.FollowCamera.Lens.OrthographicSize = zoom;
        }

        private void Render()
        {
            _game.Render(_scene.Camera, _target);
        }

        private string Describe(string label, List<Step> steps)
        {
            return $"{label}, medians of {steps.Count} rounds: first frame built {Median(steps.Select(step => step.BuildMs[0])):F2} ms and rendered {Median(steps.Select(step => step.RenderMs[0])):F2} ms, the whole frame {Median(steps.Select(step => step.FrameMs[0])):F2} ms; the worst of its {steps[0].BuildMs.Count} frames built and rendered {Median(steps.Select(step => step.WorstMs)):F2} ms (worst round {steps.Max(step => step.WorstMs):F2}), the whole frame {Median(steps.Select(step => step.FrameMs.Max())):F2} ms; built in these frames {Median(steps.Select(step => step.BuildMs.Sum())):F2} ms; the last frame built and rendered {Median(steps.Select(step => step.BuildMs[^1] + step.RenderMs[^1])):F2} ms, the whole frame {Median(steps.Select(step => step.FrameMs[^1])):F2} ms";
        }

        /// <summary>The strips made so far, shown or not.</summary>
        private int CountStrips(Transform root)
        {
            return root.GetComponentsInChildren<MeshRenderer>(true).Length;
        }

        private double Time(Action action)
        {
            long start = Stopwatch.GetTimestamp();
            action();
            double ms = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
            _measured.Add(ms);
            return ms;
        }

        private List<double> Medians(List<double[]> rounds)
        {
            return Enumerable.Range(0, rounds[0].Length).Select(i => Median(rounds.Select(round => round[i]))).ToList();
        }

        private double Median(IEnumerable<double> ms)
        {
            var sorted = ms.OrderBy(value => value).ToList();
            return sorted[sorted.Count / 2];
        }

        /// <summary>A meadow by its middle cell, the one the camera stands over, and its size.</summary>
        private string Name(List<Vector3Int> cells)
        {
            var middle = cells[cells.Count / 2];
            return $"({middle.x}, {middle.y}) of {cells.Count} cells";
        }

        /// <summary>The frames after one move of the camera, in milliseconds: the meadows' part, the render call, the whole frame.</summary>
        private sealed class Step
        {
            public List<double> BuildMs { get; } = new List<double>();

            public List<double> RenderMs { get; } = new List<double>();

            public List<double> FrameMs { get; } = new List<double>();

            public double WorstMs => BuiltAndRendered().Max();

            public double WorstOverCheapestMs => WorstMs - BuiltAndRendered().Min();

            private IEnumerable<double> BuiltAndRendered()
            {
                return BuildMs.Zip(RenderMs, (build, render) => build + render);
            }
        }
    }
}
