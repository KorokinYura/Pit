using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using NUnit.Framework;
using Unity.Profiling;
using Unity.Profiling.LowLevel;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// The rendered frames of a performance test: every frame renders the main camera into a texture of the given screen
    /// size, as the game view would (a batchmode editor has no Game view, so nothing else renders it; the test sets the
    /// camera's aspect to the size's, checked here), and a measured frame records its time
    /// (<see cref="Time.unscaledDeltaTime"/>), the render call's time and the render counters (batches, draw calls,
    /// SetPass calls; 0 where the editor does not count them), and the main profiler markers of the frame (the player loop's
    /// phases, the system groups, Pit's own markers, garbage collection, shader and asset loading), so the slowest frame can
    /// be split by what took its time.
    /// </summary>
    public sealed class RenderedFrames : IDisposable
    {
        private readonly GameScenes _game;
        private readonly Camera _camera;
        private readonly RenderTexture _target;
        private ProfilerRecorder _batches;
        private ProfilerRecorder _drawCalls;
        private ProfilerRecorder _setPassCalls;
        private readonly List<(string Name, ProfilerRecorder Recorder)> _markers = new List<(string, ProfilerRecorder)>();
        private readonly List<double[]> _markerMs = new List<double[]>();

        public RenderedFrames(GameScenes game, Camera camera, int width, int height)
        {
            Assert.That(camera.aspect, Is.EqualTo((float)width / height).Within(1e-4f), $"the camera shows a {width}x{height} screen's aspect");
            _game = game;
            _camera = camera;
            Width = width;
            Height = height;
            _target = new RenderTexture(Width, Height, 24);
            _batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            _drawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            _setPassCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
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
        }

        public int Width { get; }

        public int Height { get; }

        public List<double> FrameMs { get; } = new List<double>();

        public List<double> RenderMs { get; } = new List<double>();

        public List<long> Batches { get; } = new List<long>();

        public List<long> DrawCalls { get; } = new List<long>();

        public List<long> SetPassCalls { get; } = new List<long>();

        /// <summary>
        /// Renders the camera and lets one frame pass; a measured frame records its time, read in the next frame (a frame's
        /// own work shows in the delta time that follows it).
        /// </summary>
        public IEnumerator Next(bool isMeasured)
        {
            long start = Stopwatch.GetTimestamp();
            _game.Render(_camera, _target);
            double rendered = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
            yield return null;
            if (!isMeasured)
            {
                yield break;
            }

            FrameMs.Add(Time.unscaledDeltaTime * 1000.0);
            RenderMs.Add(rendered);
            Batches.Add(_batches.LastValue);
            DrawCalls.Add(_drawCalls.LastValue);
            SetPassCalls.Add(_setPassCalls.LastValue);
            _markerMs.Add(_markers.Select(marker => marker.Recorder.LastValue / 1e6).ToArray());
        }

        /// <summary>The 99th percentile of the measured frames, in milliseconds.</summary>
        public double P99Ms()
        {
            var sorted = FrameMs.OrderBy(ms => ms).ToArray();
            return sorted[(int)(sorted.Length * 0.99)];
        }

        /// <summary>The render counters' averages and most, for the printout.</summary>
        public string Counters()
        {
            return $"batches {Batches.Average():F0} (most {Batches.Max()}), draw calls {DrawCalls.Average():F0} (most {DrawCalls.Max()}), SetPass calls {SetPassCalls.Average():F0} (most {SetPassCalls.Max()})";
        }

        /// <summary>
        /// The slowest measured frame (its index among the measured frames) and the markers that took the most of it, as
        /// "name ms", next to each marker's average over the measured frames.
        /// </summary>
        public string WorstFrameSplit()
        {
            const int shown = 12;
            int worst = FrameMs.IndexOf(FrameMs.Max());
            var split = _markers.Select((marker, i) => (marker.Name, Ms: _markerMs[worst][i], Average: _markerMs.Average(frame => frame[i])))
                .OrderByDescending(marker => marker.Ms).Take(shown);
            return $"worst frame {worst} of {FrameMs.Count}: " + string.Join(", ", split.Select(marker => $"{marker.Name} {marker.Ms:F2} (avg {marker.Average:F2})"));
        }

        public void Dispose()
        {
            foreach (var marker in _markers)
            {
                marker.Recorder.Dispose();
            }

            _batches.Dispose();
            _drawCalls.Dispose();
            _setPassCalls.Dispose();
            _target.Release();
            Object.Destroy(_target);
        }

        /// <summary>The markers a frame is split by: the player loop and its phases, system groups and systems, Pit's markers, GC, shader and asset work.</summary>
        private bool IsSplitMarker(string name)
        {
            return name == "PlayerLoop" || name.StartsWith("Initialization.") || name.StartsWith("EarlyUpdate.") || name.StartsWith("FixedUpdate.")
                || name.StartsWith("PreUpdate.") || name.StartsWith("Update.") || name.StartsWith("PreLateUpdate.") || name.StartsWith("PostLateUpdate.")
                || name.Contains("VContainer") || name.Contains("Tick") || name.EndsWith("SystemGroup") || name.EndsWith("System") || name.Contains("Pit.")
                || name.StartsWith("GC.") || name.StartsWith("Shader.") || name.StartsWith("Loading.") || name.StartsWith("Instantiate")
                || name.StartsWith("Gfx.") || name.Contains("Render") || name.StartsWith("TextMeshPro") || name.Contains("Canvas");
        }
    }
}
