using NUnit.Framework;
using Pit.Presentation.Units;
using Pit.Tests.Support;

namespace Pit.Tests.Presentation
{
    public sealed class TickClockTests
    {
        private SimTestWorld _sim = null!;
        private TickClock _clock = null!;

        [SetUp]
        public void CreateWorld()
        {
            _sim = new SimTestWorld();
            _clock = new TickClock(_sim.World);
        }

        [TearDown]
        public void DisposeWorld()
        {
            _sim.Dispose();
        }

        [Test]
        public void Alpha_GrowsOverOneTickAndClamps()
        {
            _sim.Tick();

            _clock.Observe(10f);

            // TestConfig runs 10 ticks per second: one tick lasts 0.1 s.
            Assert.That(_clock.Alpha(10f), Is.EqualTo(0f));
            Assert.That(_clock.Alpha(10.05f), Is.EqualTo(0.5f).Within(1e-4f));
            Assert.That(_clock.Alpha(11f), Is.EqualTo(1f));
            Assert.That(_clock.Alpha(9f), Is.EqualTo(0f));
        }

        [Test]
        public void SecondsOf_TicksAtTheSimulationRate()
        {
            Assert.That(_clock.SecondsOf(4), Is.EqualTo(0f), "no rate before a tick is seen");
            _sim.Tick();

            _clock.Observe(1f);

            // TestConfig runs 10 ticks per second.
            Assert.That(_clock.SecondsOf(4), Is.EqualTo(0.4f).Within(1e-6f));
            Assert.That(_clock.SecondsOf(0), Is.EqualTo(0f));
        }

        [Test]
        public void IsNewTick_OnlyOnceAfterATick()
        {
            _sim.Tick();

            _clock.Observe(1f);
            Assert.That(_clock.IsNewTick, Is.True);
            Assert.That(_clock.Tick, Is.EqualTo(_sim.CurrentTick));

            _clock.Observe(1.02f);
            Assert.That(_clock.IsNewTick, Is.False);

            _sim.Tick();
            _clock.Observe(1.04f);
            Assert.That(_clock.IsNewTick, Is.True);
            Assert.That(_clock.Tick, Is.EqualTo(_sim.CurrentTick));
        }

        [Test]
        public void SeenAt_IsTheFirstObservationOfTheTick()
        {
            _sim.Tick();
            _clock.Observe(10f);

            // A later frame of the same tick keeps the moment the tick was first seen.
            _clock.Observe(10.05f);

            Assert.That(_clock.Alpha(10.05f), Is.EqualTo(0.5f).Within(1e-4f));
        }
    }
}
