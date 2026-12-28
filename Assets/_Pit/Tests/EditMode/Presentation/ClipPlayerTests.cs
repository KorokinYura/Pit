using NUnit.Framework;
using Pit.Presentation.Units;

namespace Pit.Tests.Presentation
{
    public sealed class ClipPlayerTests
    {
        private readonly ClipPlayer _player = default;

        [Test]
        public void LoopFrame_Wraps()
        {
            // 4 frames at 8 fps: a loop takes 0.5 s.
            Assert.That(_player.LoopFrame(4, 8f, 0f), Is.EqualTo(0));
            Assert.That(_player.LoopFrame(4, 8f, 0.1f), Is.EqualTo(0));
            Assert.That(_player.LoopFrame(4, 8f, 0.2f), Is.EqualTo(1));
            Assert.That(_player.LoopFrame(4, 8f, 0.375f), Is.EqualTo(3));
            Assert.That(_player.LoopFrame(4, 8f, 0.5f), Is.EqualTo(0));
            Assert.That(_player.LoopFrame(4, 8f, 10.13f), Is.EqualTo(1));
        }

        [Test]
        public void LoopFrame_BeforeTheStart_FirstFrame()
        {
            Assert.That(_player.LoopFrame(4, 8f, -0.3f), Is.EqualTo(0));
        }

        [Test]
        public void OnceFrame_HoldsLast()
        {
            Assert.That(_player.OnceFrame(3, 8f, 0f), Is.EqualTo(0));
            Assert.That(_player.OnceFrame(3, 8f, 0.25f), Is.EqualTo(2));
            Assert.That(_player.OnceFrame(3, 8f, 0.375f), Is.EqualTo(2));
            Assert.That(_player.OnceFrame(3, 8f, 100f), Is.EqualTo(2));
            Assert.That(_player.OnceFrame(3, 8f, -1f), Is.EqualTo(0));
        }

        [Test]
        public void BackwardFrame_LastToFirst_HoldsBoth()
        {
            // 3 frames at 8 fps last 0.375 s.
            Assert.That(_player.BackwardFrame(3, 8f, -1f), Is.EqualTo(2), "before the start");
            Assert.That(_player.BackwardFrame(3, 8f, 0f), Is.EqualTo(2));
            Assert.That(_player.BackwardFrame(3, 8f, 0.2f), Is.EqualTo(1));
            Assert.That(_player.BackwardFrame(3, 8f, 0.3f), Is.EqualTo(0));
            Assert.That(_player.BackwardFrame(3, 8f, 100f), Is.EqualTo(0));
        }

        [Test]
        public void PassingFrame_EndsAfterTheLast()
        {
            // 3 frames at 8 fps last 0.375 s.
            Assert.That(_player.PassingFrame(3, 8f, 0f), Is.EqualTo(0));
            Assert.That(_player.PassingFrame(3, 8f, 0.2f), Is.EqualTo(1));
            Assert.That(_player.PassingFrame(3, 8f, 0.37f), Is.EqualTo(2));
            Assert.That(_player.PassingFrame(3, 8f, 0.375f), Is.EqualTo(-1));
            Assert.That(_player.PassingFrame(3, 8f, 100f), Is.EqualTo(-1));
            Assert.That(_player.PassingFrame(3, 8f, -1f), Is.EqualTo(0), "before the start");
        }

        [TestCase(0f, 0)]
        [TestCase(0.24f, 0)]
        [TestCase(0.26f, 1)]
        [TestCase(0.99f, 3)]
        [TestCase(1f, 3)]
        [TestCase(5f, 3)]
        [TestCase(-1f, 0)]
        public void ShareFrame_EvenShares_LastHolds(float share, int frame)
        {
            Assert.That(_player.ShareFrame(4, share), Is.EqualTo(frame));
        }

        [Test]
        public void AttackFrame_HitFrameAtImpact()
        {
            // 4 frames, the hit on frame 2, 0.4 s to the impact: frames 0 and 1 share the time before it.
            Assert.That(_player.AttackFrame(4, 2, 10f, 0f, 0.4f), Is.EqualTo(0));
            Assert.That(_player.AttackFrame(4, 2, 10f, 0.1f, 0.4f), Is.EqualTo(0));
            Assert.That(_player.AttackFrame(4, 2, 10f, 0.2f, 0.4f), Is.EqualTo(1));
            Assert.That(_player.AttackFrame(4, 2, 10f, 0.39f, 0.4f), Is.EqualTo(1));
            Assert.That(_player.AttackFrame(4, 2, 10f, 0.4f, 0.4f), Is.EqualTo(2));
            Assert.That(_player.AttackFrame(4, 2, 10f, -1f, 0.4f), Is.EqualTo(0), "before the start");
        }

        [Test]
        public void AttackFrame_AfterHit_PlaysAtClipRate_ThenEnds()
        {
            // After the impact at 0.4 s: 10 frames per second, so frame 2 until 0.5 s, frame 3 until 0.6 s, then the end.
            Assert.That(_player.AttackFrame(4, 2, 10f, 0.45f, 0.4f), Is.EqualTo(2));
            Assert.That(_player.AttackFrame(4, 2, 10f, 0.55f, 0.4f), Is.EqualTo(3));
            Assert.That(_player.AttackFrame(4, 2, 10f, 0.65f, 0.4f), Is.EqualTo(-1));
            Assert.That(_player.AttackFrame(4, 2, 10f, 100f, 0.4f), Is.EqualTo(-1));
        }

        [Test]
        public void NextHitFrame_HoldsTheHit_ThenWindsUp_HitFrameAtImpact()
        {
            // The hit on frame 2 of 4, 0.5 s to the next, 0.1 s held: frames 0 and 1 share the 0.4 s left.
            Assert.That(NextHit(0f), Is.EqualTo(2));
            Assert.That(NextHit(0.09f), Is.EqualTo(2));
            Assert.That(NextHit(0.11f), Is.EqualTo(0));
            Assert.That(NextHit(0.29f), Is.EqualTo(0));
            Assert.That(NextHit(0.31f), Is.EqualTo(1));
            Assert.That(NextHit(0.49f), Is.EqualTo(1));
            Assert.That(NextHit(0.5f), Is.EqualTo(2));
            Assert.That(NextHit(0.65f), Is.EqualTo(3), "after the last hit as after any");
            Assert.That(NextHit(0.75f), Is.EqualTo(-1));

            int NextHit(float elapsed) => _player.NextHitFrame(4, 2, 10f, elapsed, 0.5f, 0.1f);
        }

        [Test]
        public void NextHitFrame_NoTimeBeyondTheHold_ShowsOnlyTheHit()
        {
            foreach (float elapsed in new[] { 0f, 0.05f, 0.099f, 0.1f })
            {
                Assert.That(_player.NextHitFrame(4, 2, 10f, elapsed, 0.1f, 0.3f), Is.EqualTo(2), $"{elapsed} s");
            }
        }

        /// <summary>From one blow of the clip to the next: the frames between them alone share the time.</summary>
        [Test]
        public void AttackFrame_FromALaterFrame_SharesTheTimeFromThere()
        {
            // The blow before on frame 2, this one on frame 5, 0.3 s apart.
            Assert.That(Between(-1f), Is.EqualTo(2), "before the start");
            Assert.That((Between(0f), Between(0.09f), Between(0.11f), Between(0.21f), Between(0.29f)), Is.EqualTo((2, 2, 3, 4, 4)));
            Assert.That((Between(0.3f), Between(0.45f)), Is.EqualTo((5, 6)));

            int Between(float elapsed) => _player.AttackFrame(8, 5, 10f, elapsed, 0.3f, firstFrame: 2);
        }

        [Test]
        public void NextHitFrame_FromALaterFrame_WindsUpFromThere()
        {
            // Held for 0.1 s, then frames 3 and 4 share 0.2 s.
            Assert.That((Next(0f), Next(0.11f), Next(0.19f), Next(0.21f), Next(0.3f)), Is.EqualTo((5, 3, 3, 4, 5)));

            int Next(float elapsed) => _player.NextHitFrame(8, 5, 10f, elapsed, 0.3f, 0.1f, firstFrame: 3);
        }

        [Test]
        public void AttackFrame_NoTimeToImpact_StartsAtTheHitFrame()
        {
            Assert.That(_player.AttackFrame(4, 2, 10f, 0f, 0f), Is.EqualTo(2));
            Assert.That(_player.AttackFrame(4, 2, 10f, 0.15f, 0f), Is.EqualTo(3));
        }

        [Test]
        public void AttackFrame_HitOnTheFirstFrame_HoldsItUntilTheImpact()
        {
            Assert.That(_player.AttackFrame(3, 0, 10f, 0.3f, 0.4f), Is.EqualTo(0));
            Assert.That(_player.AttackFrame(3, 0, 10f, 0.55f, 0.4f), Is.EqualTo(1));
        }
    }
}
