using NUnit.Framework;
using Pit.Sim.Core;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Core
{
    /// <summary>
    /// The clock, the random state and the id counter live on a runtime entity, so a re-stream of the Simulation subscene
    /// (its baked SimConfig entity destroyed and created again) leaves them as they were.
    /// </summary>
    public sealed class SimStateTests
    {
        private const uint LoadedTick = 400_000;
        private const uint LoadedRandomState = 123_456_789;
        private const ulong LoadedNextId = 500;

        [Test]
        public void Restream_KeepsClockRandomAndIds()
        {
            using var sim = new SimTestWorld(decisions: false, ticks: 2);
            sim.SetSingleton(new SimClock { Tick = LoadedTick });
            sim.SetSingleton(new SimRandom { Value = new Unity.Mathematics.Random { state = LoadedRandomState } });
            sim.SetSingleton(new PersistentIdAllocator { NextValue = LoadedNextId });

            sim.RestreamConfig();

            Assert.That(sim.GetSingleton<SimClock>().Tick, Is.EqualTo(LoadedTick));
            Assert.That(sim.GetSingleton<SimRandom>().Value.state, Is.EqualTo(LoadedRandomState));
            Assert.That(sim.GetSingleton<PersistentIdAllocator>().NextValue, Is.EqualTo(LoadedNextId));
        }

        [Test]
        public void Restream_ThenTick_KeepsOneStateEntity()
        {
            using var sim = new SimTestWorld(decisions: false, ticks: 2);
            sim.SetSingleton(new SimClock { Tick = LoadedTick });

            sim.RestreamConfig();
            sim.Tick();

            Assert.That(Count<SimClock>(sim), Is.EqualTo(1));
            Assert.That(Count<SimRandom>(sim), Is.EqualTo(1));
            Assert.That(Count<PersistentIdAllocator>(sim), Is.EqualTo(1));
            Assert.That(sim.GetSingleton<SimClock>().Tick, Is.EqualTo(LoadedTick + 1));
        }

        /// <summary>While the subscene is out (no SimConfig) the whole simulation waits, the clock too.</summary>
        [Test]
        public void ConfigMissing_ClockStands()
        {
            using var sim = new SimTestWorld(decisions: false, ticks: 2);
            using var config = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<SimConfig>());
            sim.EntityManager.RemoveComponent<SimConfig>(config.GetSingletonEntity());

            sim.Tick(3);

            Assert.That(sim.GetSingleton<SimClock>().Tick, Is.EqualTo(2u));
        }

        [Test]
        public void Bootstrap_CreatesStateOnceWithTheConfigSeed()
        {
            using var world = new World("SimState");
            var bootstrap = world.CreateSystem<SimStateBootstrapSystem>();
            var config = new TestConfig().CreateSimConfig();
            config.RandomSeed = 77;
            world.EntityManager.CreateSingleton(config);

            bootstrap.Update(world.Unmanaged);
            bootstrap.Update(world.Unmanaged);

            Assert.That(Count<SimClock>(world.EntityManager), Is.EqualTo(1));
            Assert.That(Count<SimRandom>(world.EntityManager), Is.EqualTo(1));
            Assert.That(Count<PersistentIdAllocator>(world.EntityManager), Is.EqualTo(1));
            Assert.That(Single<SimClock>(world.EntityManager).Tick, Is.EqualTo(0u));
            Assert.That(Single<SimRandom>(world.EntityManager).Value.state, Is.EqualTo(new Unity.Mathematics.Random(77).state));
            Assert.That(Single<PersistentIdAllocator>(world.EntityManager).NextValue, Is.EqualTo(1ul));
        }

        /// <summary>A hand-made config with seed 0 (the baker already turns 0 into 1) still gives a valid random source.</summary>
        [Test]
        public void Bootstrap_ZeroSeed_GivesValidRandom()
        {
            using var world = new World("SimState");
            var bootstrap = world.CreateSystem<SimStateBootstrapSystem>();
            var config = new TestConfig().CreateSimConfig();
            config.RandomSeed = 0;
            world.EntityManager.CreateSingleton(config);

            bootstrap.Update(world.Unmanaged);

            Assert.That(Single<SimRandom>(world.EntityManager).Value.state, Is.EqualTo(new Unity.Mathematics.Random(1).state));
        }

        [Test]
        public void Bootstrap_WithoutConfig_Waits()
        {
            using var world = new World("SimState");
            var bootstrap = world.CreateSystem<SimStateBootstrapSystem>();

            bootstrap.Update(world.Unmanaged);
            Assert.That(Count<SimClock>(world.EntityManager), Is.EqualTo(0), "no config yet");

            world.EntityManager.CreateSingleton(new TestConfig().CreateSimConfig());
            bootstrap.Update(world.Unmanaged);
            Assert.That(Count<SimClock>(world.EntityManager), Is.EqualTo(1), "once the config is there");
        }

        private int Count<T>(SimTestWorld sim) where T : unmanaged, IComponentData
        {
            return Count<T>(sim.EntityManager);
        }

        private int Count<T>(EntityManager entityManager) where T : unmanaged, IComponentData
        {
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<T>());
            return query.CalculateEntityCount();
        }

        private T Single<T>(EntityManager entityManager) where T : unmanaged, IComponentData
        {
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<T>());
            return query.GetSingleton<T>();
        }
    }
}
