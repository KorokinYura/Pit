using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.Core;
using Pit.Tests.Timing;
using Unity.Entities;
using Unity.Profiling;
using Unity.Profiling.LowLevel;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;
using VContainer;
using Object = UnityEngine.Object;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// The rendered frames of a performance test: every frame renders the main camera into a texture of the given screen
    /// size, as the game view would (a batchmode editor has no Game view, so nothing else renders it; the test sets the
    /// camera's aspect to the size's, checked here), and a measured frame records its time
    /// (<see cref="Time.unscaledDeltaTime"/>), the render call's time and the render counters (batches, draw calls,
    /// SetPass calls, vertices; 0 where the editor does not count them), and the main profiler markers of the frame (the player loop's
    /// phases, the system groups, Pit's own markers, garbage collection, shader and asset loading), so the slowest frame can
    /// be split by what took its time. A measured frame also records whether the simulation ticked in it (the
    /// <see cref="SimClock"/> tick changed since the previous frame): on a fast machine most frames have no fixed tick, so
    /// an average over all frames hides the tick's cost, and the tests assert on the tick frames.
    /// In a player (tools/run-player-speed.ps1) the camera draws to the window by itself, so a frame is only waited for and
    /// its render time is the main thread's part of drawing it (the marker <see cref="RenderPhase"/>); while the set lives
    /// nothing holds the frames back (no vertical sync, no frame rate limit, running unfocused too), and the printout adds
    /// the times of the threads and the graphics card (<see cref="ThreadTimes"/>). A set of another size than the player was
    /// started for ignores its test.
    /// </summary>
    public sealed class RenderedFrames : IDisposable
    {
        /// <summary>The tick frames a set measures before it asserts, unless the constructor was given another number.</summary>
        public const int TickFrames = 300;
        /// <summary>
        /// The default most frames a set measures while waiting for <see cref="TickFrames"/> tick frames: at 10 ticks a second,
        /// 300 tick frames fit in 8000 frames up to about 260 frames a second (the WallDense runs take 2500 to 4100; the Big
        /// field's take 4578 to 6884, so <c>BigFieldTests</c> sets its own capacity; the editor's runs set no targetFrameRate or
        /// vSync). A player gets more (<see cref="FrameRoom"/>).
        /// </summary>
        public const int MaxFrames = 8000;
        /// <summary>The driver making a resource for what is uploaded; blend tilemaps with many tiles can set it off in every frame (views-and-maps.md).</summary>
        public const string ScratchMemory = "GfxDeviceD3D12.ReserveScratchMemory";
        private const string RenderPhase = "PostLateUpdate.FinishFrameRendering";

        private readonly GameScenes _game;
        private readonly MeasuredTime _measured = new MeasuredTime();
        private readonly EntityQuery _clock;
        private readonly Camera _camera;
        // What a frame is drawn into; null in a player, which draws to its window.
        private readonly RenderTexture? _target;
        // In a player only, as the fields below it.
        private readonly ThreadTimes? _threads;
        private readonly DrawingWork _drawing = new DrawingWork();
        private readonly UnheldFrames? _unheld;
        private readonly int _renderPhase;
        private int _unfocused;
        private uint _lastTick;
        private ProfilerRecorder _batches;
        private ProfilerRecorder _drawCalls;
        private ProfilerRecorder _setPassCalls;
        private ProfilerRecorder _vertices;
        private ProfilerRecorder _garbage;
        private readonly List<(string Name, ProfilerRecorder Recorder)> _markers = new List<(string, ProfilerRecorder)>();
        // The per-frame lists and marker times are allocated up front, so the bookkeeping of a measured frame allocates nothing.
        private readonly int _capacity;
        private readonly int _tickFrames;
        private readonly float[] _markerMs;
        private int _recorded;
        // Whose fight is counted (CountFights); null in a set that needs none.
        private int? _fightLocation;
        // The group that must not die in that fight; Null when nobody looks after it.
        private Entity _fighters;
        private int _fightTickFrames;
        // The frame that runs now also looked at the fight, so it isn't measured.
        private bool _hasLooked;

        /// <param name="capacity">The most frames it measures, in a player more (<see cref="FrameRoom"/>); an assertion fails past it. The lists and marker times are allocated for it.</param>
        /// <param name="tickFrames">The tick frames <see cref="NeedsTickFrames"/> waits for.</param>
        public RenderedFrames(GameScenes game, Camera camera, int width, int height, int capacity = MaxFrames, int tickFrames = TickFrames)
        {
            if (game.DrawsToWindow)
            {
                game.RequireWindow(width, height);
            }

            Assert.That(camera.aspect, Is.EqualTo((float)width / height).Within(1e-4f), $"the camera shows a {width}x{height} screen's aspect");
            _game = game;
            _camera = camera;
            capacity = new FrameRoom(game.DrawsToWindow).Of(capacity, tickFrames);
            _capacity = capacity;
            _tickFrames = tickFrames;
            FrameMs = new List<double>(capacity);
            RenderMs = new List<double>(capacity);
            Batches = new List<long>(capacity);
            DrawCalls = new List<long>(capacity);
            SetPassCalls = new List<long>(capacity);
            Vertices = new List<long>(capacity);
            GarbageBytes = new List<long>(capacity);
            IsTickFrame = new List<bool>(capacity);
            _clock = game.World.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<SimClock>());
            _lastTick = ReadTick();
            Width = width;
            Height = height;
            _batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            _drawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            _setPassCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            _vertices = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Vertices Count");
            _garbage = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            var available = new List<ProfilerRecorderHandle>();
            ProfilerRecorderHandle.GetAvailable(available);
            foreach (var handle in available)
            {
                var description = ProfilerRecorderHandle.GetDescription(handle);
                if (description.UnitType == ProfilerMarkerDataUnit.TimeNanoseconds && IsSplitMarker(description.Name))
                {
                    _markers.Add((description.Name, new ProfilerRecorder(handle, 1, ProfilerRecorderOptions.Default | ProfilerRecorderOptions.StartImmediately)));
                }
            }

            _markerMs = new float[capacity * _markers.Count];
            if (!game.DrawsToWindow)
            {
                _target = new RenderTexture(Width, Height, 24);
                return;
            }

            _renderPhase = _markers.FindIndex(marker => marker.Name == RenderPhase);
            Assert.That(_renderPhase, Is.Not.Negative, $"the profiler has the marker {RenderPhase}");
            _threads = new ThreadTimes(FrameTimingManager.GetCpuTimerFrequency(), capacity);
            _unheld = new UnheldFrames();
        }

        public int Width { get; }

        public int Height { get; }

        public List<double> FrameMs { get; }

        public List<double> RenderMs { get; }

        /// <summary>The same without a player's broken readings (<see cref="MarkerReadings"/>), for the averages.</summary>
        public MarkerReadings RenderReadings => new MarkerReadings(RenderMs.Select(ms => (double?)ms));

        public List<long> Batches { get; }

        public List<long> DrawCalls { get; }

        public List<long> SetPassCalls { get; }

        public List<long> Vertices { get; }

        /// <summary>The managed memory each frame allocated.</summary>
        public List<long> GarbageBytes { get; }

        /// <summary>
        /// Per measured frame, whether the simulation ticked in it. Valid only for a set whose <see cref="Next"/> runs every
        /// frame: a frame it skips folds its tick into the next one it measures (the switch sets of <c>BigFieldTests</c>
        /// start a frame late, so their flags are not used).
        /// </summary>
        public List<bool> IsTickFrame { get; }

        public int TickFrameCount { get; private set; }

        /// <summary>
        /// Counts the measured tick frames whose tick left an enemy of the location with a target, for a test that says there is a
        /// fight: <see cref="TickSplit"/> prints them, <see cref="AssertFought"/> asks for them. The look takes place in the frame after
        /// the tick's, which <see cref="Next"/> therefore leaves out of the set.
        /// </summary>
        /// <param name="fighters">A group whose members get their health back in that frame once half of it is gone, so that the fight lasts for the whole set.</param>
        public void CountFights(int locationIndex, Entity fighters = default)
        {
            _fightLocation = locationIndex;
            _fighters = fighters;
        }

        /// <summary>That <see cref="CountFights"/> found a fight.</summary>
        /// <param name="overShare">In more than this share of the measured tick frames.</param>
        public void AssertFought(double overShare = 0.0)
        {
            Assert.That(_fightTickFrames, Is.GreaterThan(overShare * TickFrameCount), $"an enemy had a target in the {TickFrameCount} measured tick frames");
        }

        /// <summary>
        /// Renders the camera (a player's draws by itself) and lets one frame pass; a measured frame records its time, read
        /// in the next frame (a frame's own work shows in the delta time that follows it).
        /// </summary>
        public IEnumerator Next(bool isMeasured)
        {
            long start = Stopwatch.GetTimestamp();
            // Not the one above: Stopwatch counts from the player's start, the timings of the threads don't.
            long stamp = ProfilerUnsafeUtility.Timestamp;
            if (_target != null)
            {
                _game.Render(_camera, _target);
            }

            double rendered = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
            yield return null;
            // The simulation runs at the end of the Update phase, after this coroutine resumes: a tick read here is the
            // one of the frame the delta time below covers.
            uint tick = ReadTick();
            bool isTick = tick != _lastTick;
            _lastTick = tick;
            _threads?.Collect();
            bool hasLooked = _hasLooked;
            _hasLooked = false;
            if (!isMeasured || hasLooked)
            {
                yield break;
            }

            if (_recorded >= _capacity)
            {
                // Only on failure does the message allocate.
                Assert.Fail($"more than {_capacity} measured frames");
            }

            IsTickFrame.Add(isTick);
            TickFrameCount += isTick ? 1 : 0;
            FrameMs.Add(Time.unscaledDeltaTime * 1000.0);
            _measured.Add(FrameMs[^1]);
            Batches.Add(_batches.LastValue);
            DrawCalls.Add(_drawCalls.LastValue);
            SetPassCalls.Add(_setPassCalls.LastValue);
            Vertices.Add(_vertices.LastValue);
            GarbageBytes.Add(_garbage.LastValue);
            for (int i = 0; i < _markers.Count; i++)
            {
                _markerMs[_recorded * _markers.Count + i] = (float)(_markers[i].Recorder.LastValue / 1e6);
            }

            if (_threads != null)
            {
                _threads.Add(stamp);
                _unfocused += Application.isFocused ? 0 : 1;
                rendered = MarkerMs(_recorded, _renderPhase);
            }

            RenderMs.Add(rendered);
            _recorded++;
            if (isTick && _fightLocation is { } location)
            {
                _fightTickFrames += _game.HasEnemyWithATarget(location) ? 1 : 0;
                if (_fighters != Entity.Null)
                {
                    _game.RestoreHealth(_fighters, belowPercent: 50);
                }

                _hasLooked = true;
            }
        }

        /// <summary>
        /// Whether fewer tick frames than the set waits for (<see cref="TickFrames"/> unless the constructor was given another
        /// number) are measured yet; fails once the set's capacity (<see cref="MaxFrames"/> unless the constructor was given
        /// another) is measured without them.
        /// </summary>
        public bool NeedsTickFrames()
        {
            if (TickFrameCount >= _tickFrames)
            {
                return false;
            }

            Assert.That(FrameMs.Count, Is.LessThan(_capacity), $"{_tickFrames} frames with a simulation tick within {_capacity} measured frames (got {TickFrameCount})");
            return true;
        }

        /// <summary>The times of the measured frames the simulation ticked in, in milliseconds.</summary>
        public List<double> TickFrameMs()
        {
            return FrameMs.Where((ms, i) => IsTickFrame[i]).ToList();
        }

        /// <summary>The times of the measured frames without a tick, in milliseconds.</summary>
        public List<double> OtherFrameMs()
        {
            return FrameMs.Where((ms, i) => !IsTickFrame[i]).ToList();
        }

        /// <summary>How many measured tick frames took longer than some milliseconds.</summary>
        public int TickFramesOver(double ms)
        {
            return TickFrameMs().Count(frame => frame > ms);
        }

        /// <summary>The 99th percentile of some frame times, in milliseconds.</summary>
        public double P99Ms(List<double> frameMs)
        {
            var sorted = frameMs.OrderBy(ms => ms).ToArray();
            return sorted[(int)(sorted.Length * 0.99)];
        }

        /// <summary>
        /// The tick and other frames' counts, averages and p99, the worst frame, and the garbage collection time (GC.*
        /// markers) of the five slowest tick frames, for the printout.
        /// </summary>
        public string TickSplit()
        {
            const int slowest = 5;
            var tickMs = TickFrameMs();
            var otherMs = OtherFrameMs();
            int worst = FrameMs.IndexOf(FrameMs.Max());
            string other = otherMs.Count > 0 ? $"average {otherMs.Average():F2} ms, p99 {P99Ms(otherMs):F2} ms" : "none";
            var gcMarkers = Enumerable.Range(0, _markers.Count).Where(i => _markers[i].Name.StartsWith("GC.")).ToArray();
            var slowestTicks = Enumerable.Range(0, FrameMs.Count).Where(i => IsTickFrame[i]).OrderByDescending(i => FrameMs[i]).Take(slowest);
            string gc = string.Join(", ", slowestTicks.Select(i => $"{FrameMs[i]:F2} ms with GC {gcMarkers.Sum(marker => KnownMs(i, marker)):F2} ms"));
            string fight = _fightLocation == null ? string.Empty : $", an enemy with a target in {_fightTickFrames} of them";
            return $"{tickMs.Count} tick frames{fight}: average {tickMs.Average():F2} ms, p99 {P99Ms(tickMs):F2} ms; {otherMs.Count} other frames: {other}; worst frame {FrameMs[worst]:F2} ms ({(IsTickFrame[worst] ? "a tick frame" : "no tick")}); the {slowest} slowest tick frames: {gc}{Threads()}";
        }

        /// <summary>The render counters' averages and most, for the printout.</summary>
        public string Counters()
        {
            return $"batches {Batches.Average():F0} (most {Batches.Max()}), draw calls {DrawCalls.Average():F0} (most {DrawCalls.Max()}), SetPass calls {SetPassCalls.Average():F0} (most {SetPassCalls.Max()}), vertices {Vertices.Average():F0} (most {Vertices.Max()})";
        }

        /// <summary>
        /// The average and worst per measured frame of the summed time of the markers a name matches, for the printout
        /// ("none" when no marker matches), and how many frames were left out for a broken reading, if any
        /// (<see cref="MarkerReadings"/>).
        /// </summary>
        public string MarkerTimes(string label, Func<string, bool> isMatch)
        {
            var matched = Enumerable.Range(0, _markers.Count).Where(i => isMatch(_markers[i].Name)).ToArray();
            if (matched.Length == 0)
            {
                return $"{label} none";
            }

            // Not a number when one of them is broken, and so is their sum.
            var perFrame = new MarkerReadings(Enumerable.Range(0, _recorded).Select(frame => (double?)matched.Sum(i => KnownMs(frame, i))));
            return $"{label} average {perFrame.Average:F2} ms, worst {perFrame.Worst:F2} ms{perFrame.Note}";
        }

        /// <summary>The markers that take the most of a tick frame, for the printout.</summary>
        public string LargestTickMarkers()
        {
            return new LargestMarkers().Summary(IsTickFrame, _markers.Select(marker => marker.Name).ToList(), (frame, marker) => MarkerMs(frame, marker));
        }

        /// <summary>A measured frame's time of a marker, in milliseconds; 0 when the profiler has no such marker, NaN when its reading is broken (<see cref="MarkerReadings"/>).</summary>
        public double MarkerMsAt(int frame, string name)
        {
            int marker = _markers.FindIndex(recorded => recorded.Name == name);
            return marker < 0 ? 0.0 : KnownMs(frame, marker);
        }

        /// <summary>
        /// The UI canvases' main thread time per frame, rebuilding and batching what changed; the drawing isn't
        /// in it. The canvas follows the screen, not this set's texture, unless the test gave it to the camera, so it
        /// prints the canvas's size too.
        /// </summary>
        public string CanvasTimes()
        {
            const string marker = "PostLateUpdate.PlayerUpdateCanvases";
            Assert.That(_markers.Any(recorded => recorded.Name == marker), Is.True, $"the profiler has the marker {marker}");
            var canvas = _game.Container.Resolve<Canvas>();
            return $"{MarkerTimes("UI canvas", name => name == marker)} (on a {canvas.pixelRect.width}x{canvas.pixelRect.height} screen at scale {canvas.scaleFactor})";
        }

        /// <summary>
        /// The slowest measured frame (its index among the measured frames) and the markers that took the most of it, as
        /// "name ms", next to each marker's average over the measured frames.
        /// </summary>
        public string WorstFrameSplit()
        {
            return FrameSplit("worst frame", FrameMs.IndexOf(FrameMs.Max()));
        }

        /// <summary>The named markers' times in the slowest measured frame, as "name ms" ("none" for a marker not recorded).</summary>
        public string WorstFrameMarkers(params string[] names)
        {
            int worst = FrameMs.IndexOf(FrameMs.Max());
            return string.Join(", ", names.Select(name =>
            {
                int marker = _markers.FindIndex(recorded => recorded.Name == name);
                return marker < 0 ? $"{name} none" : $"{name} {KnownMs(worst, marker):F2}";
            }));
        }

        /// <summary>The managed memory the slowest measured frame allocated, for the printout.</summary>
        public string WorstFrameGarbage()
        {
            return $"garbage {GarbageBytes[FrameMs.IndexOf(FrameMs.Max())] / 1024.0:F1} KB";
        }

        /// <summary>The same for the slowest measured frame the simulation ticked in.</summary>
        public string SlowestTickFrameSplit()
        {
            int slowest = Enumerable.Range(0, FrameMs.Count).Where(i => IsTickFrame[i]).OrderByDescending(i => FrameMs[i]).First();
            return FrameSplit($"slowest tick frame ({FrameMs[slowest]:F2} ms)", slowest);
        }

        /// <summary>The same for one measured frame (its index among the measured frames), under a label.</summary>
        public string FrameSplit(string label, int frame)
        {
            const int shown = 12;
            var split = _markers.Select((marker, i) => (marker.Name, Ms: KnownMs(frame, i), Average: AverageMs(i)))
                .OrderByDescending(marker => marker.Ms).Take(shown);
            return $"{label} {frame} of {FrameMs.Count}: " + string.Join(", ", split.Select(marker => $"{marker.Name} {marker.Ms:F2} (avg {marker.Average:F2})"));
        }

        public void Dispose()
        {
            _measured.Dispose();
            _clock.Dispose();
            foreach (var marker in _markers)
            {
                marker.Recorder.Dispose();
            }

            _batches.Dispose();
            _drawCalls.Dispose();
            _setPassCalls.Dispose();
            _vertices.Dispose();
            _garbage.Dispose();
            if (_target != null)
            {
                _target.Release();
                Object.Destroy(_target);
                return;
            }

            _unheld?.Dispose();
        }

        /// <summary>A player's part of the printout; nothing in the editor. The script looks for the words in capitals and the unfocused frames.</summary>
        private string Threads()
        {
            if (_threads == null)
            {
                return string.Empty;
            }

            string heldBack = _threads.IsHeldBack ? "; HELD BACK by the screen, so the frame times are the screen's, not the game's" : string.Empty;
            string untimed = _threads.IsTooLittleTimed ? "; TOO FEW FRAMES TIMED, so the threads' and the graphics card's times say little, nor whether the screen held the frames back" : string.Empty;
            return $"; {_threads.Summary(IsTickFrame)}; {_drawing.Summary(IsTickFrame, FindMarkerMs)}; the window was unfocused in {_unfocused} of the frames{heldBack}{untimed}";
        }

        private double? FindMarkerMs(int frame, string name)
        {
            int marker = _markers.FindIndex(recorded => recorded.Name == name);
            return marker < 0 ? null : MarkerMs(frame, marker);
        }

        private double AverageMs(int marker)
        {
            return new MarkerReadings(Enumerable.Range(0, _recorded).Select(frame => (double?)MarkerMs(frame, marker))).Average;
        }

        /// <summary>A measured frame's time of a marker, NaN when its reading is broken.</summary>
        private double KnownMs(int frame, int marker)
        {
            return new MarkerReadings(new double?[] { MarkerMs(frame, marker) }).Average;
        }

        private float MarkerMs(int frame, int marker)
        {
            return _markerMs[frame * _markers.Count + marker];
        }

        private uint ReadTick()
        {
            return _clock.GetSingleton<SimClock>().Tick;
        }

        /// <summary>The markers a frame is split by: the player loop and its phases, system groups and systems, Pit's markers, GC, shader and asset work.</summary>
        private bool IsSplitMarker(string name)
        {
            return name == "PlayerLoop" || name == ScratchMemory || name.StartsWith("Initialization.") || name.StartsWith("EarlyUpdate.") || name.StartsWith("FixedUpdate.")
                || name.StartsWith("PreUpdate.") || name.StartsWith("Update.") || name.StartsWith("PreLateUpdate.") || name.StartsWith("PostLateUpdate.")
                || name.Contains("VContainer") || name.Contains("Tick") || name.EndsWith("SystemGroup") || name.EndsWith("System") || name.Contains("Pit.")
                || name.StartsWith("GC.") || name.StartsWith("Shader.") || name.StartsWith("Loading.") || name.StartsWith("Instantiate")
                || name.StartsWith("Gfx.") || name.Contains("Render") || name.StartsWith("TextMeshPro") || name.Contains("Canvas");
        }
    }
}
