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
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.Tilemaps;
using VContainer;
using Object = UnityEngine.Object;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// What the field's meadows cost when they are made: on entry, where the map is searched for them, when each is built, and in
    /// the first frame drawn after it, where the strips it shows go to the graphics card. Printed only. The copy of the
    /// field lies over the map the game draws, so a frame's own time isn't the game's: compare it with the steady one beside it.
    /// </summary>
    [Category("Performance")]
    public sealed class MeadowBuildTests
    {
        private const string FieldKey = "field";
        private const int Width = 1920;
        private const int Height = 1080;
        private const int Rounds = 20;
        private const int ViewRounds = 5;
        // So little is seen that only the meadow under the camera is near.
        private const float NarrowZoom = 0.1f;
        // More than the field's meadows have band heights, so the last frames are steady ones.
        private const int StepFrames = 24;
        // A wheel turned fast: the next notch comes before all is built.
        private const int NotchFrames = 4;
        private const float CameraDistance = 10f;

        // Where a group's arrival builds the most cells of meadow at once, by the boxes of the meadows a 16:9 screen touches: at MaxZoom
        // and at DefaultZoom.
        private readonly Vector3Int _mostBuiltFar = new Vector3Int(64, 84, 0);
        private readonly Vector3Int _mostBuiltNear = new Vector3Int(100, 148, 0);
        private readonly GameScenes _game = new GameScenes();
        private readonly MeadowPainter _painter = new MeadowPainter();
        private readonly List<Object> _created = new List<Object>();
        // Every measured frame by what it followed.
        private readonly Dictionary<string, List<Step>> _steps = new Dictionary<string, List<Step>>();
        private PresentationConfig _config = null!;
        private PresentationScene _scene = null!;
        private MeadowStrips? _strips;
        private RenderTexture _target = null!;
        // The cells of each of the painted field's meadows, those that touch, as MeadowFinder groups them.
        private List<List<Vector3Int>> _meadows = null!;

        [TearDown]
        public void TearDown()
        {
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
        /// Each meadow in the near band height, the dearer one: it has twice the strips. One whose box reaches over the middle of
        /// another (the parts of a meadow a road runs through) is built with it, and their time is one, printed for the first.
        /// </summary>
        [UnityTest]
        public IEnumerator FieldMeadows_Build_Printed()
        {
            yield return SetUpScene();
            // The largest meadow whole, still in the near strips.
            float viewZoom = _config.GrassWideZoom - 0.5f * _config.ZoomStep;
            var drawMs = new List<double>();
            var buildMs = new List<double[]>();
            var uploadMs = new List<double[]>();
            // The meadows a build was for, the same in every round.
            var built = new List<List<Vector3Int>>();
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
                    _scene.Camera.orthographicSize = NarrowZoom;
                    int before = root.childCount;
                    double build = Time(_strips!.Sync);
                    if (root.childCount == before)
                    {
                        continue;
                    }

                    _scene.Camera.orthographicSize = viewZoom;
                    double first = Time(Render);
                    built.Add(cells);
                    builds.Add(build);
                    uploads.Add(first - Time(Render));
                }

                Assert.That(root.childCount, Is.EqualTo(_meadows.Count), "every meadow is built");

                if (round > 0)
                {
                    drawMs.Add(draw);
                    buildMs.Add(builds.ToArray());
                    uploadMs.Add(uploads.ToArray());
                }

                // Those of the height built here: a Sync that finds nothing missing builds the other one ahead, hidden.
                stripCount = root.GetComponentsInChildren<MeshRenderer>().Length;
                _strips!.Clear();
                Object.Destroy(map.gameObject);
                yield return null;
            }

            var each = Medians(buildMs);
            var eachUpload = Medians(uploadMs);
            int dearest = each.IndexOf(each.Max());
            TestContext.WriteLine($"[Perf] the field's {_meadows.Count} meadows in {each.Count} builds, {_meadows.Sum(cells => cells.Count)} cells, {stripCount} near strips, medians of {Rounds} rounds: found on entry in {Median(drawMs):F2} ms (worst {drawMs.Max():F2}); each built, and the first frame drawn with it longer than the next: {string.Join(", ", built.Select((cells, i) => $"{Name(cells)} {each[i]:F2} and {eachUpload[i]:F2} ms"))}; the dearest, {Name(built[dearest])}, {each[dearest]:F2} ms (worst {buildMs.Max(builds => builds.Max()):F2}) and {eachUpload[dearest]:F2} ms (worst {uploadMs.Max(uploads => uploads.Max()):F2})");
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
            yield return SetUpScene();
            for (int round = 0; round <= ViewRounds; round++)
            {
                if (round == 1)
                {
                    // The first round compiled the jobs.
                    _steps.Clear();
                }

                var map = CreateMap();
                var entry = FieldAsset().EntryPosition;
                var places = _meadows.Select(cells => map.Decor.GetCellCenterWorld(cells[cells.Count / 2]))
                    .Prepend(map.Decor.GetCellCenterWorld(new Vector3Int((int)entry.x, (int)entry.y, 0))).ToList();
                foreach (float zoom in new[] { _config.DefaultZoom, _config.MaxZoom })
                {
                    yield return DrawAnew(map);
                    yield return Watch($"the field entered at zoom {zoom}", places[0], zoom, StepFrames);
                }

                foreach (var (cell, zoom) in new[] { (_mostBuiltFar, _config.MaxZoom), (_mostBuiltNear, _config.DefaultZoom) })
                {
                    yield return DrawAnew(map);
                    yield return Watch($"the field entered over ({cell.x}, {cell.y}) at zoom {zoom}", map.Decor.GetCellCenterWorld(cell), zoom, StepFrames);
                }

                for (int i = 0; i < places.Count; i++)
                {
                    yield return DrawAnew(map);
                    yield return Watch("settling", places[i], _config.MinZoom, StepFrames);
                    for (float zoom = _config.MinZoom + _config.ZoomStep; zoom <= _config.MaxZoom; zoom += _config.ZoomStep)
                    {
                        yield return Watch($"notch out to {zoom} over {(i == 0 ? "the entry" : $"meadow {i}")}", places[i], zoom, NotchFrames);
                    }
                }

                var largest = places[1 + _meadows.IndexOf(_meadows.OrderByDescending(cells => cells.Count).First())];
                float near = _config.GrassWideZoom - _config.ZoomStep;
                yield return DrawAnew(map);
                yield return Watch("settling", largest, near, 1);
                yield return Watch("the first switch to the wide strips", largest, _config.GrassWideZoom, StepFrames);
                yield return Watch("the switch back", largest, near, StepFrames);
                yield return Watch("the repeated switch", largest, _config.GrassWideZoom, StepFrames);
                _strips!.Clear();
                Object.Destroy(map.gameObject);
                yield return null;
            }

            Assert.That(_steps.Values.Sum(steps => steps.Sum(step => step.BuildMs.Sum())), Is.GreaterThan(0.0));
            foreach (var (label, steps) in _steps.Where(step => step.Key.StartsWith("the ")))
            {
                TestContext.WriteLine($"[Perf] {Describe(label, steps)}");
            }

            var notches = _steps.Where(step => step.Key.StartsWith("notch")).ToList();
            // Over the notch's own cheapest frame: the farther out, the dearer every frame is.
            var worst = notches.OrderByDescending(notch => Median(notch.Value.Select(step => step.WorstOverCheapestMs))).First();
            TestContext.WriteLine($"[Perf] the worst of {notches.Count} notches out, {Median(worst.Value.Select(step => step.WorstOverCheapestMs)):F2} ms over its cheapest frame: {Describe(worst.Key, worst.Value)}");
        }

        private IEnumerator SetUpScene()
        {
            yield return _game.Load();
            _config = _game.Container.Resolve<PresentationConfig>();
            _scene = _painter.CreateScene(_config.DefaultZoom);
            _created.Add(_scene.gameObject);
            _scene.Camera.aspect = (float)Width / Height;
            _target = new RenderTexture(Width, Height, 24);
            _created.Add(_target);
            _meadows = FindMeadows(FieldAsset().Map!.Decor);
            _strips = _painter.CreateStrips(_config, _scene, _game.Container.Resolve<Wind>());
        }

        private LocationAsset FieldAsset()
        {
            Assert.That(_game.Container.Resolve<ContentAssetIndex>().TryGetLocation(new ContentId(FieldKey), out var field), Is.True);
            return field!;
        }

        /// <summary>The field as it is shipped, its meadows not drawn yet.</summary>
        private LocationMap CreateMap()
        {
            var map = Object.Instantiate(FieldAsset().Map!);
            _created.Add(map.gameObject);
            return map;
        }

        /// <summary>The field's meadows on a map drawn before, none of them built.</summary>
        private IEnumerator DrawAnew(LocationMap map)
        {
            _strips!.Clear();
            var before = map.transform.Find("Meadows");
            if (before != null)
            {
                Object.Destroy(before.gameObject);
            }

            // Drawing took them off the map.
            var painted = FieldAsset().Map!.Decor;
            foreach (var cell in _meadows.SelectMany(cells => cells))
            {
                map.Decor.SetTile(cell, painted.GetTile(cell));
            }

            yield return null;
            _strips.Draw(map);
        }

        private List<List<Vector3Int>> FindMeadows(Tilemap decor)
        {
            var left = new HashSet<Vector3Int>();
            foreach (var cell in decor.cellBounds.allPositionsWithin)
            {
                if (decor.GetTile(cell) is MapTile { IsSown: false, Clumps: { Length: > 0 } })
                {
                    left.Add(cell);
                }
            }

            var meadows = new List<List<Vector3Int>>();
            while (left.Count > 0)
            {
                var cells = new List<Vector3Int> { left.First() };
                left.Remove(cells[0]);
                for (int i = 0; i < cells.Count; i++)
                {
                    foreach (var step in new BoundsInt(-1, -1, 0, 3, 3, 1).allPositionsWithin)
                    {
                        if (left.Remove(cells[i] + step))
                        {
                            cells.Add(cells[i] + step);
                        }
                    }
                }

                meadows.Add(cells.OrderBy(cell => cell.y).ThenBy(cell => cell.x).ToList());
            }

            Assert.That(meadows, Is.Not.Empty, "the field has meadows");
            return meadows;
        }

        /// <summary>Some frames of the camera over a place, as the game has them: the meadows, then the picture.</summary>
        private IEnumerator Watch(string label, Vector3 place, float zoom, int frames)
        {
            LookAt(place, zoom);
            var step = new Step();
            for (int frame = 0; frame < frames; frame++)
            {
                step.BuildMs.Add(Time(_strips!.Sync));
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
        }

        private void Render()
        {
            _game.Render(_scene.Camera, _target);
        }

        private string Describe(string label, List<Step> steps)
        {
            return $"{label}, medians of {steps.Count} rounds: first frame built {Median(steps.Select(step => step.BuildMs[0])):F2} ms and rendered {Median(steps.Select(step => step.RenderMs[0])):F2} ms, the whole frame {Median(steps.Select(step => step.FrameMs[0])):F2} ms; the worst of its {steps[0].BuildMs.Count} frames built and rendered {Median(steps.Select(step => step.WorstMs)):F2} ms (worst round {steps.Max(step => step.WorstMs):F2}), the whole frame {Median(steps.Select(step => step.FrameMs.Max())):F2} ms; built in all {Median(steps.Select(step => step.BuildMs.Sum())):F2} ms; the last frame built and rendered {Median(steps.Select(step => step.BuildMs[^1] + step.RenderMs[^1])):F2} ms, the whole frame {Median(steps.Select(step => step.FrameMs[^1])):F2} ms";
        }

        private double Time(Action action)
        {
            long start = Stopwatch.GetTimestamp();
            action();
            return (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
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
