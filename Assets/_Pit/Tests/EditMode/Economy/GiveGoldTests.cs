using NUnit.Framework;
using Pit.Sim.Economy;
using Pit.Tests.Support;

namespace Pit.Tests.Economy
{
    /// <summary>The debug panel's gold request: a test tool that adds gold to the wallet.</summary>
    public sealed class GiveGoldTests
    {
        [Test]
        public void GiveGold_Adds_SumClampedToLongMax_NonPositiveRejected()
        {
            using var sim = new SimTestWorld();
            sim.Tick();
            sim.Gold = 30;

            Give(sim, 250);
            Assert.That(sim.Gold, Is.EqualTo(280));
            Assert.That(sim.RejectionReasons(), Is.Empty);

            sim.Queue(new GiveGoldRequest { Amount = 0 });
            sim.Queue(new GiveGoldRequest { Amount = -5 });
            sim.Tick();
            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { "Invalid gold amount.", "Invalid gold amount." }));
            Assert.That(sim.Gold, Is.EqualTo(280), "nothing taken");

            sim.Gold = long.MaxValue - 5;
            sim.Queue(new GiveGoldRequest { Amount = int.MaxValue });
            sim.Queue(new GiveGoldRequest { Amount = 3 });
            sim.Tick();
            Assert.That(sim.Gold, Is.EqualTo(long.MaxValue), "clamped, not wrapped");
            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(sim.CountEntitiesWith<GiveGoldRequest>(), Is.EqualTo(0), "every request is used up");
        }

        private void Give(SimTestWorld sim, int amount)
        {
            sim.Queue(new GiveGoldRequest { Amount = amount });
            sim.Tick();
        }
    }
}
