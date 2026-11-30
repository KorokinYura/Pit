using NUnit.Framework;
using Pit.Core.Sim;

namespace Pit.Core.Tests.Sim
{
    public class SimRandomTests
    {
        [Test] public void SameSeed_SameSequence() {
            var a = new SimRandom(42); var b = new SimRandom(42);
            for (int i = 0; i < 100; i++) Assert.That(a.NextInt(0, 1000), Is.EqualTo(b.NextInt(0, 1000)));
        }
        [Test] public void FromState_ContinuesSequence() {
            var a = new SimRandom(7); a.NextInt(0, 10);
            var b = SimRandom.FromState(a.State);
            Assert.That(b.NextInt(0, 1000), Is.EqualTo(a.NextInt(0, 1000)));
        }
        [Test] public void NextInt_StaysInRange() {
            var r = new SimRandom(1);
            for (int i = 0; i < 10000; i++) Assert.That(r.NextInt(3, 6), Is.InRange(3, 5));
        }
        [Test] public void RollPermille_Extremes() {
            var r = new SimRandom(1);
            for (int i = 0; i < 1000; i++) { Assert.That(r.RollPermille(0), Is.False); Assert.That(r.RollPermille(1000), Is.True); }
        }
        [Test] public void ZeroSeed_StillProducesValues() {
            var r = new SimRandom(0);
            Assert.That(Enumerable.Range(0, 20).Select(_ => r.NextInt(0, 1000)).Distinct().Count(), Is.GreaterThan(1));
        }
    }
}
