using NUnit.Framework;
using UnityEngine;

namespace Pit.Tests.PlayMode
{
    /// <summary>The timings of frames, which come some frames late, find the measured frame they belong to.</summary>
    public sealed class ThreadTimesTests
    {
        // Ten clock ticks a millisecond; the frames below last 10 ms, so 100 ticks.
        private const ulong Frequency = 10000;

        [Test]
        public void TimingsCountForTheFrameTheyStarted_LateRepeatedOrUnmeasured()
        {
            var times = new ThreadTimes(Frequency, 3);
            // Measured: the frames that start at 1000, 1100 and 1200; the one at 900 is not.
            times.Add(1050);
            times.Add(1150);
            times.Add(1250);

            times.Take(new[] { Timing(1000, 2.0), Timing(900, 50.0) }, 2);
            times.Take(new[] { Timing(1100, 4.0), Timing(1000, 2.0) }, 2);

            Assert.That(times.Summary(new[] { true, true, false }), Is.EqualTo(
                "threads of the tick frames (2 of 2 timed): main thread 3.00 ms, waiting for the screen 0.50 ms, render thread 1.50 ms, graphics card 6.00 ms (known of 2 of these frames); of the other frames: none timed"));
        }

        [Test]
        public void AFrameTheTimingsSkipped_IsLeftOut_TheNextOnesStillFindTheirs()
        {
            var times = new ThreadTimes(Frequency, 3);
            times.Add(1050);
            times.Add(1150);
            times.Add(1250);

            times.Take(new[] { Timing(1200, 8.0, 0.0), Timing(1000, 2.0) }, 2);

            Assert.That(times.Summary(new[] { true, false, false }), Is.EqualTo(
                "threads of the tick frames (1 of 1 timed): main thread 2.00 ms, waiting for the screen 0.50 ms, render thread 1.00 ms, graphics card 4.00 ms (known of 1 of these frames); of the other frames (1 of 2 timed): main thread 8.00 ms, waiting for the screen 0.50 ms, render thread 4.00 ms, graphics card not timed"));
        }

        /// <summary>
        /// A graphics driver can force vertical sync on whatever the game asks for: the main thread then waits though the
        /// graphics card was done long before. Waiting for a graphics card that takes the whole frame is honest time.
        /// </summary>
        [Test]
        public void HeldBack_OnlyWhenMostFramesWaitForTheScreenAlone()
        {
            Assert.That(Waiting(9.0, 2.0, 9.0, 2.0, 0.0, 9.0).IsHeldBack, Is.True);
            Assert.That(Waiting(9.0, 2.0, 0.0, 9.0, 0.0, 9.0).IsHeldBack, Is.False, "one frame in three");
            Assert.That(Waiting(9.0, 9.8, 9.0, 9.8, 9.0, 9.8).IsHeldBack, Is.False, "the graphics card takes the frame");
            Assert.That(new ThreadTimes(Frequency, 3).IsHeldBack, Is.False, "nothing timed");
        }

        [Test]
        public void TooLittleTimed_ALongSetWithUnderNineTenthsOfItsFrames()
        {
            Assert.That(Timed(200, 0).IsTooLittleTimed, Is.True, "none");
            Assert.That(Timed(200, 179).IsTooLittleTimed, Is.True);
            Assert.That(Timed(200, 180).IsTooLittleTimed, Is.False);
            Assert.That(Timed(10, 4).IsTooLittleTimed, Is.False, "a short set");
        }

        /// <summary>Measured frames, the first of them timed.</summary>
        private ThreadTimes Timed(int measured, int timed)
        {
            var times = new ThreadTimes(Frequency, measured);
            for (int i = 0; i < measured; i++)
            {
                ulong start = 1000 + (ulong)i * 100;
                times.Add((long)start + 50);
                if (i < timed)
                {
                    times.Take(new[] { Timing(start, 1.0) }, 1);
                }
            }

            return times;
        }

        /// <summary>Three frames of 10 ms: how long each waited for the screen, and the graphics card's time.</summary>
        private ThreadTimes Waiting(params double[] waitAndGpuMs)
        {
            var times = new ThreadTimes(Frequency, 3);
            for (int i = 0; i < 3; i++)
            {
                ulong start = 1000 + (ulong)i * 100;
                times.Add((long)start + 50);
                var timing = Timing(start, 1.0, waitAndGpuMs[i * 2 + 1]);
                timing.cpuMainThreadPresentWaitTime = waitAndGpuMs[i * 2];
                times.Take(new[] { timing }, 1);
            }

            return times;
        }

        private FrameTiming Timing(ulong start, double mainMs, double? gpuMs = null)
        {
            return new FrameTiming
            {
                frameStartTimestamp = start,
                cpuFrameTime = 10.0,
                cpuMainThreadFrameTime = mainMs,
                cpuMainThreadPresentWaitTime = 0.5,
                cpuRenderThreadFrameTime = mainMs / 2.0,
                gpuFrameTime = gpuMs ?? mainMs * 2.0,
            };
        }
    }
}
