using System.Threading;
using NUnit.Framework;
using Unity.Profiling;

namespace Pit.Tests.PlayMode
{
    public sealed class FirstMarkerRunTests
    {
        [Test]
        public void TheFirstRunsTime_OfAMarkerMadeLater()
        {
            using var run = new FirstMarkerRun("Pit.Tests.FirstMarkerRun");
            var marker = new ProfilerMarker("Pit.Tests.FirstMarkerRun");

            using (marker.Auto())
            {
                Thread.Sleep(20);
            }

            using (marker.Auto())
            {
            }

            Assert.That(run.Ms, Is.InRange(10.0, 1000.0));
        }

        [Test]
        public void AMarkerThatDoesNotRun_Null()
        {
            using var run = new FirstMarkerRun("Pit.Tests.NoSuchMarker");

            Assert.That(run.Ms, Is.Null);
        }
    }
}
