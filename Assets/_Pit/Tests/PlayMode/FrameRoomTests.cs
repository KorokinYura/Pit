using NUnit.Framework;

namespace Pit.Tests.PlayMode
{
    public sealed class FrameRoomTests
    {
        [Test]
        public void InAPlayer_RoomForItsTickFramesAt1000FramesASecond()
        {
            var room = new FrameRoom(true);

            Assert.That(room.Of(8000, 300), Is.EqualTo(30000));
            Assert.That(room.Of(24000, 60), Is.EqualTo(24000), "never less than the set asks for");
            Assert.That(room.Of(8, 300), Is.EqualTo(8), "a few chosen frames");
        }

        [Test]
        public void InTheEditor_TheSetsOwnRoom()
        {
            Assert.That(new FrameRoom(false).Of(8000, 300), Is.EqualTo(8000));
        }
    }
}
