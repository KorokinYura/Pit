using NUnit.Framework;

namespace Pit.Tests.PlayMode
{
    public sealed class DrawingWorkTests
    {
        [Test]
        public void EachMarkerByItself_TickFramesAndOthers()
        {
            var isTickFrame = new[] { true, false, true };

            string summary = new DrawingWork().Summary(isTickFrame, (frame, marker) => marker switch
            {
                "RenderLoop.DrawSRPBatcher" => frame + 1.0,
                "RenderLoop.Draw" => 0.5,
                _ => null,
            });

            Assert.That(summary, Is.EqualTo("drawing on the worker threads (each marker summed over all threads, not frame time; one can lie in another, so don't add them up): tick frames RenderLoop.DrawSRPBatcher 2.00 ms (2 of 2 frames), RenderLoop.Draw 0.50 ms (2 of 2 frames), ExecuteRenderQueueJob none; other frames RenderLoop.DrawSRPBatcher 2.00 ms (1 of 1 frames), RenderLoop.Draw 0.50 ms (1 of 1 frames), ExecuteRenderQueueJob none"));
        }

        /// <summary>The profiler reads close to the least number there is for some frames of a marker on worker threads.</summary>
        [Test]
        public void ABrokenReading_IsLeftOut_AndTheShareSaysSo()
        {
            var readings = new[] { 2.0, long.MinValue / 1e6, 4.0 };

            Assert.That(new DrawingWork().Summary(new[] { true, true, true }, (frame, _) => readings[frame]), Does.Contain("tick frames RenderLoop.DrawSRPBatcher 3.00 ms (2 of 3 frames), "));
        }

        [Test]
        public void NoFrameOfAKind_None()
        {
            Assert.That(new DrawingWork().Summary(new[] { true }, (_, _) => 1.0), Does.EndWith("; other frames RenderLoop.DrawSRPBatcher none, RenderLoop.Draw none, ExecuteRenderQueueJob none"));
        }
    }
}
