using NUnit.Framework;

namespace Pit.Tests.PlayMode
{
    public sealed class MarkerReadingsTests
    {
        private const double Broken = long.MinValue / 1e6;

        [Test]
        public void ABrokenReading_IsLeftOut_AndCounted()
        {
            var readings = new MarkerReadings(new double?[] { 2.0, Broken, 0.0, 4.0 });

            Assert.That((readings.Average, readings.Worst, readings.LeftOut), Is.EqualTo((2.0, 4.0, 1)));
            Assert.That(readings.Note, Is.EqualTo(" (1 frames with a broken reading left out)"));
        }

        [Test]
        public void NothingBroken_NoNote()
        {
            var readings = new MarkerReadings(new double?[] { 2.0, 4.0 });

            Assert.That((readings.Average, readings.Worst, readings.LeftOut, readings.Note), Is.EqualTo((3.0, 4.0, 0, string.Empty)));
        }

        [Test]
        public void NoKnownReading_NotANumber()
        {
            Assert.That(new MarkerReadings(new double?[] { Broken }).Average, Is.NaN);
            Assert.That(new MarkerReadings(new double?[] { null }).Worst, Is.NaN);
            Assert.That(new MarkerReadings(new double?[] { null }).LeftOut, Is.Zero, "a marker the profiler doesn't have is not a broken one");
        }
    }
}
