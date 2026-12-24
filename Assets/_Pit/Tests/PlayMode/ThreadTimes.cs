using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// What the main thread, the render thread and the graphics card took of the measured frames of a player, from
    /// <see cref="FrameTimingManager"/> (always on in a development build). A frame's timing comes about four frames late, so
    /// it is matched by the clock: a measured frame is the one whose start and end lie around the moment given for it. The
    /// last frames of a set, whose timings came too late, stay untimed.
    /// </summary>
    public sealed class ThreadTimes
    {
        // More than come late, so a frame whose timing was not ready is still found in the next one.
        private const int LatestFrames = 8;
        // A frame that waits longer for the screen, and leaves the graphics card idle longer, did not run as fast as it could.
        private const double IdleMs = 1.0;
        // Of a set this long nearly every frame gets its timing.
        private const int LongSet = 100;
        private const double TimedShare = 0.9;

        private readonly double _ticksPerMs;
        private readonly FrameTiming[] _latest = new FrameTiming[LatestFrames];
        // Per measured frame, allocated up front: a moment in it, and its timing (all 0 while it has none).
        private readonly long[] _stamps;
        private readonly FrameTiming[] _timings;
        private int _count;
        // The first measured frame that may still get its timing.
        private int _next;

        /// <param name="clockFrequency">Of the timings' and the stamps' clock, in ticks a second.</param>
        /// <param name="capacity">The most frames measured.</param>
        public ThreadTimes(ulong clockFrequency, int capacity)
        {
            _ticksPerMs = clockFrequency / 1000.0;
            _stamps = new long[capacity];
            _timings = new FrameTiming[capacity];
        }

        /// <summary>
        /// Whether most of the timed frames waited for the screen though the graphics card was done with them: something
        /// outside the game, as a graphics driver that forces vertical sync on, sets how long they take.
        /// </summary>
        public bool IsHeldBack
        {
            get
            {
                var timed = Timed();
                int waiting = timed.Count(timing => timing.cpuMainThreadPresentWaitTime > IdleMs
                    && timing.cpuFrameTime - Math.Max(timing.gpuFrameTime, timing.cpuRenderThreadFrameTime) > IdleMs);
                return waiting * 2 > timed.Count;
            }
        }

        /// <summary>
        /// Whether a long set has timings for too few of its frames, so neither their averages nor <see cref="IsHeldBack"/>
        /// says anything of the set. Never of a short one, whose last frames, always untimed, are much of it.
        /// </summary>
        public bool IsTooLittleTimed => _count >= LongSet && Timed().Count < _count * TimedShare;

        /// <summary>Counts a frame as measured, by a moment in it on the timings' clock (<see cref="ProfilerUnsafeUtility.Timestamp"/>).</summary>
        public void Add(long stamp)
        {
            _stamps[_count++] = stamp;
        }

        /// <summary>Takes the timings that are ready; once in every frame.</summary>
        public void Collect()
        {
            FrameTimingManager.CaptureFrameTimings();
            Take(_latest, (int)FrameTimingManager.GetLatestTimings(LatestFrames, _latest));
        }

        /// <summary>Gives the timings, the newest first, to the measured frames they are of; one taken before, or of a frame that is not measured, is skipped.</summary>
        public void Take(FrameTiming[] latest, int count)
        {
            for (int i = count - 1; i >= 0; i--)
            {
                double start = latest[i].frameStartTimestamp;
                while (_next < _count && _stamps[_next] < start)
                {
                    _next++;
                }

                if (_next < _count && _stamps[_next] < start + latest[i].cpuFrameTime * _ticksPerMs)
                {
                    _timings[_next++] = latest[i];
                }
            }
        }

        /// <summary>The averages of the tick frames and of the others, for the printout.</summary>
        public string Summary(IReadOnlyList<bool> isTickFrame)
        {
            return $"threads of the tick frames{Averages(isTickFrame, true)}; of the other frames{Averages(isTickFrame, false)}";
        }

        private List<FrameTiming> Timed()
        {
            return _timings.Where(timing => timing.cpuFrameTime > 0.0).ToList();
        }

        private string Averages(IReadOnlyList<bool> isTickFrame, bool isTick)
        {
            var frames = Enumerable.Range(0, _count).Where(i => isTickFrame[i] == isTick).ToList();
            var timed = frames.Select(i => _timings[i]).Where(timing => timing.cpuFrameTime > 0.0).ToList();
            if (timed.Count == 0)
            {
                return ": none timed";
            }

            // Unity reports 0 for a frame whose time of the graphics card it did not get (its FrameTimingManager page), and none
            // comes later.
            var drawn = timed.Where(timing => timing.gpuFrameTime > 0.0).ToList();
            string gpu = drawn.Count > 0 ? FormattableString.Invariant($"{drawn.Average(timing => timing.gpuFrameTime):F2} ms (known of {drawn.Count} of these frames)") : "not timed";
            return FormattableString.Invariant($" ({timed.Count} of {frames.Count} timed): main thread {timed.Average(timing => timing.cpuMainThreadFrameTime):F2} ms, waiting for the screen {timed.Average(timing => timing.cpuMainThreadPresentWaitTime):F2} ms, render thread {timed.Average(timing => timing.cpuRenderThreadFrameTime):F2} ms, graphics card {gpu}");
        }
    }
}
