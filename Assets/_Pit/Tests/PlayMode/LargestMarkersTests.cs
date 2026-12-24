using System.Linq;
using NUnit.Framework;

namespace Pit.Tests.PlayMode
{
    public sealed class LargestMarkersTests
    {
        private const string Lead = "the largest markers of a tick frame, on average, with another frame's average in brackets (one can lie in another, so don't add them up; * on worker threads or summed over all threads): ";

        private readonly bool[] _isTickFrame = { true, false, true };

        [Test]
        public void OrderedByTheTickFrames_WorkerThreadsMarked_WaitsLeftOut()
        {
            var names = new[] { "Small", "Gfx.WaitForRenderThread", "RenderLoop.Draw", "TilemapRenderer.GeometryJob", "ExecuteRenderQueueJob", "PlayerLoop" };
            var tickMs = new[] { 1.0, 99.0, 3.0, 2.0, 4.0, 5.0 };

            string summary = new LargestMarkers().Summary(_isTickFrame, names, (frame, marker) => _isTickFrame[frame] ? tickMs[marker] : 10.0 * (marker + 1));

            Assert.That(summary, Is.EqualTo(Lead + "PlayerLoop 5.00 ms (60.00), ExecuteRenderQueueJob* 4.00 ms (50.00), RenderLoop.Draw* 3.00 ms (30.00), TilemapRenderer.GeometryJob* 2.00 ms (40.00), Small 1.00 ms (10.00)"));
        }

        [Test]
        public void ABrokenReading_IsLeftOut_AMarkerOfNothingElseToo()
        {
            const double broken = long.MinValue / 1e6;

            string summary = new LargestMarkers().Summary(_isTickFrame, new[] { "Half", "Broken" }, (frame, marker) => marker == 1 || frame == 0 ? broken : 2.0);

            Assert.That(summary, Is.EqualTo(Lead + "Half 2.00 ms (2.00) (1 frames with a broken reading left out)"));
        }

        [Test]
        public void ABrokenReadingOfAnotherFrame_IsNotedInItsBrackets()
        {
            const double broken = long.MinValue / 1e6;
            var isTickFrame = new[] { true, false, false };

            string summary = new LargestMarkers().Summary(isTickFrame, new[] { "Half" }, (frame, _) => frame == 1 ? broken : 2.0);

            Assert.That(summary, Is.EqualTo(Lead + "Half 2.00 ms (2.00 (1 frames with a broken reading left out))"));
        }

        [Test]
        public void NoOtherFrameKnown_SaysNone()
        {
            const double broken = long.MinValue / 1e6;

            string withoutFrames = new LargestMarkers().Summary(new[] { true }, new[] { "Half" }, (_, _) => 2.0);
            string allBroken = new LargestMarkers().Summary(_isTickFrame, new[] { "Half" }, (frame, _) => _isTickFrame[frame] ? 2.0 : broken);

            Assert.That(withoutFrames, Is.EqualTo(Lead + "Half 2.00 ms (none)"));
            Assert.That(allBroken, Is.EqualTo(Lead + "Half 2.00 ms (none (1 frames with a broken reading left out))"));
        }

        [Test]
        public void TwentyFiveAtMost()
        {
            var names = Enumerable.Range(0, 30).Select(i => $"M{i}").ToArray();

            string summary = new LargestMarkers().Summary(_isTickFrame, names, (_, marker) => marker);

            Assert.That(summary, Does.Contain("M29 29.00").And.Contain("M5 5.00").And.Not.Contain("M4 4.00"));
        }
    }
}
