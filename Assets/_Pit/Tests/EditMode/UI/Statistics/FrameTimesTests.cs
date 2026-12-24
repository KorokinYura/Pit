using System;
using NUnit.Framework;
using Pit.UI.Statistics;

namespace Pit.Tests.UI.Statistics
{
    /// <summary>The frame times' ring: the mean of the last half second and the worst of the last three seconds. Eighths and quarters add up exactly.</summary>
    public sealed class FrameTimesTests
    {
        private const float Frame = 0.125f;

        [Test]
        public void FirstRefresh_OnceHalfASecondPassed_ThenEveryHalfSecond()
        {
            var frames = Make();
            for (int i = 1; i <= 8; i++)
            {
                Assert.That(frames.TryAdd(Frame), Is.True);
                Assert.That(frames.IsRefreshed, Is.EqualTo(i % 4 == 0), $"frame {i}");
                Assert.That(frames.Mean, Is.EqualTo(i < 4 ? 0f : Frame), $"frame {i}");
            }
        }

        [Test]
        public void Mean_OfTheLastHalfSecond_NotOfWhatWasBefore()
        {
            var frames = Make();
            Add(frames, Frame, 4);
            Add(frames, 0.0625f, 8);

            Assert.That(frames.IsRefreshed, Is.True, "precondition");
            Assert.That(frames.Mean, Is.EqualTo(0.0625f));
            Assert.That(frames.Worst, Is.EqualTo(Frame), "the worst looks further back");
        }

        /// <summary>The mean is of the time per frame, so a rate made of it is frames over seconds.</summary>
        [Test]
        public void Mean_UnevenFrames_SecondsOverFrames()
        {
            var frames = Make();
            frames.TryAdd(0.25f);
            frames.TryAdd(Frame);
            frames.TryAdd(Frame);

            Assert.That(frames.Mean, Is.EqualTo(0.5f / 3f).Within(1e-6f));
            Assert.That(frames.Worst, Is.EqualTo(0.25f));
        }

        [Test]
        public void Worst_SlidesOut_ThreeSecondsAfterTheFrame()
        {
            var frames = Make();
            frames.TryAdd(0.5f);
            Add(frames, Frame, 20);
            Assert.That(frames.Worst, Is.EqualTo(0.5f), "2.5 seconds after it");

            Add(frames, Frame, 4);
            Assert.That(frames.Worst, Is.EqualTo(Frame), "3 seconds after it");
        }

        /// <summary>A frame longer than every span is shown at once and is gone as any other.</summary>
        [Test]
        public void LongFrame_RefreshesAtOnce_IsMeanAndWorst_ThenGoes()
        {
            var frames = Make();
            Add(frames, Frame, 2);
            frames.TryAdd(5f);
            Assert.That((frames.IsRefreshed, frames.Mean, frames.Worst), Is.EqualTo((true, 5f, 5f)));

            Add(frames, Frame, 4);
            Assert.That((frames.Mean, frames.Worst), Is.EqualTo((Frame, 5f)));
            Add(frames, Frame, 20);
            Assert.That(frames.Worst, Is.EqualTo(Frame));
        }

        [Test]
        public void Restart_ForgetsAll_AndTheNextFrames()
        {
            var frames = Make();
            frames.TryAdd(1f);
            frames.Restart();
            Assert.That((frames.Newest, frames.Mean, frames.Worst, frames.IsRefreshed), Is.EqualTo((0f, 0f, 0f, false)));

            // Written out: the frame itself and the two the engine may have queued behind it.
            for (int i = 0; i < 3; i++)
            {
                Assert.That(frames.TryAdd(7f), Is.False, "the load's frame and those queued behind it");
            }

            Add(frames, Frame, 4);
            Assert.That((frames.IsRefreshed, frames.Mean, frames.Worst), Is.EqualTo((true, Frame, Frame)));
        }

        [Test]
        public void FullRing_KeepsTheNewest()
        {
            var frames = new FrameTimes(4, 0.5f, 3f);
            frames.TryAdd(1f);
            Add(frames, Frame, 4);

            Assert.That((frames.Newest, frames.Mean, frames.Worst), Is.EqualTo((Frame, Frame, Frame)));
        }

        [Test]
        public void NoTime_NoFrame()
        {
            var frames = Make();
            Assert.That(frames.TryAdd(0f), Is.False);
            Assert.That(frames.Newest, Is.Zero);
            Assert.That(() => new FrameTimes(0, 0.5f, 3f), Throws.TypeOf<ArgumentOutOfRangeException>());
        }

        private FrameTimes Make()
        {
            return new FrameTimes(64, 0.5f, 3f);
        }

        private void Add(FrameTimes frames, float seconds, int count)
        {
            for (int i = 0; i < count; i++)
            {
                frames.TryAdd(seconds);
            }
        }
    }
}
