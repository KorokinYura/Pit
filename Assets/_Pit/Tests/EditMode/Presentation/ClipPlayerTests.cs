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
    }
}
