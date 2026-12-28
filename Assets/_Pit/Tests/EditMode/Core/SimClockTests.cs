using NUnit.Framework;
using Pit.Sim.Core;
using Pit.Tests.Support;

namespace Pit.Tests.Core
{
    public sealed class SimClockTests
    {
        [Test]
        public void Tick_AdvancesClockByOne()
        {
            using var sim = new SimTestWorld();
            sim.Tick(3);
            Assert.That(sim.GetSingleton<SimClock>().Tick, Is.EqualTo(3u));
        }

        [Test]
        public void EventEntities_LiveUntilNextTick()
        {
            using var sim = new SimTestWorld();
            var evt = sim.EntityManager.CreateEntity(typeof(SimEvent));
            Assert.That(sim.EntityManager.Exists(evt), Is.True);
            sim.Tick();
            Assert.That(sim.EntityManager.Exists(evt), Is.False);
        }

        [Test]
        public void PersistentIdAllocator_StartsAtOneAndIncrements()
        {
            var allocator = new PersistentIdAllocator { NextValue = 1 };
            Assert.That(allocator.Allocate(), Is.EqualTo(1ul));
            Assert.That(allocator.Allocate(), Is.EqualTo(2ul));
        }

        [Test]
        public void SimRandom_RollPermilleBounds()
        {
            var random = new SimRandom { Value = new Unity.Mathematics.Random(5) };
            for (int i = 0; i < 1000; i++)
            {
                Assert.That(random.RollPermille(0), Is.False);
                Assert.That(random.RollPermille(1000), Is.True);
            }
        }

        [Test]
        public void SimRandom_RollPerMillionBounds()
        {
            var random = new SimRandom { Value = new Unity.Mathematics.Random(5) };
            for (int i = 0; i < 1000; i++)
            {
                Assert.That(random.RollPerMillion(0), Is.False);
                Assert.That(random.RollPerMillion(1_000_000), Is.True);
            }
        }

        [Test]
        public void SimRandom_RollPerMillion_HitsInMillionths()
        {
            var random = new SimRandom { Value = new Unity.Mathematics.Random(5) };
            int hits = 0;
            for (int i = 0; i < 1_000_000; i++)
            {
                hits += random.RollPerMillion(1000) ? 1 : 0;
            }

            // The deviation is about 32.
            Assert.That(hits, Is.EqualTo(1000).Within(150));
        }

        [Test]
        public void SameSeed_SameSequence()
        {
            var a = new SimRandom { Value = new Unity.Mathematics.Random(9) };
            var b = new SimRandom { Value = new Unity.Mathematics.Random(9) };
            for (int i = 0; i < 100; i++)
            {
                Assert.That(a.RollPermille(500), Is.EqualTo(b.RollPermille(500)));
            }
        }
    }
}
