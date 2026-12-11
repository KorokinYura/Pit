using NUnit.Framework;
using Pit.Presentation.Units;
using Pit.Tests.Support;
using Pit.UI.Common;

namespace Pit.Tests.UI
{
    public sealed class TickHoldTests
    {
        private SimTestWorld _sim = null!;
        private TickClock _clock = null!;
        private TickHold<int> _hold = null!;

        [SetUp]
        public void SetUp()
        {
            _sim = new SimTestWorld();
            _clock = new TickClock(_sim.World);
            _hold = new TickHold<int>(_clock);
            NextTick();
        }

        [TearDown]
        public void TearDown()
        {
            _sim.Dispose();
        }

        [Test]
        public void Hold_HeldUntilATickHasRun_OnlyItsKey()
        {
            Assert.That(_hold.IsAny, Is.False);

            _hold.Hold(1);
            _hold.Hold(3);
            Assert.That((_hold.IsHeld(1), _hold.IsHeld(2), _hold.IsHeld(3), _hold.IsAny), Is.EqualTo((true, false, true, true)));
            _clock.Observe(1f);
            Assert.That(_hold.IsHeld(1), Is.True, "frames without a tick");

            NextTick();
            Assert.That((_hold.IsHeld(1), _hold.IsHeld(3), _hold.IsAny), Is.EqualTo((false, false, false)));
            _hold.Hold(2);
            Assert.That((_hold.IsHeld(1), _hold.IsHeld(2)), Is.EqualTo((false, true)), "held anew");
        }

        [Test]
        public void HasLetGo_OnceAfterTheTick_AlsoWhenAQueryLetGoFirst()
        {
            Assert.That(_hold.HasLetGo(), Is.False, "nothing held");
            _hold.Hold(1);
            Assert.That(_hold.HasLetGo(), Is.False, "no tick yet");

            NextTick();
            Assert.That(_hold.IsAny, Is.False);
            Assert.That(_hold.HasLetGo(), Is.True);
            Assert.That(_hold.HasLetGo(), Is.False, "once");

            NextTick();
            Assert.That(_hold.HasLetGo(), Is.False, "nothing was held in that tick");
        }

        private void NextTick()
        {
            _sim.Tick();
            _clock.Observe(0f);
        }
    }
}
