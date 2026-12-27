using System.Linq;
using NUnit.Framework;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Locations;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Tests.Combat
{
    /// <summary>Health and mana come back once every RegenRules.IntervalTicks (50 here), 1% of the maximum in these tests.</summary>
    public sealed class RegenerationTests
    {
        private const int Interval = 50;

        [Test]
        public void Tick50_ManaAndHealthRise()
        {
            using var sim = Started();
            var hero = sim.HireInArena();
            Set(sim, hero, health: 40, mana: 30);

            TickToRegen(sim);

            Assert.That((HealthOf(sim, hero), ManaOf(sim, hero)), Is.EqualTo((41, 31)));
        }

        [Test]
        public void BetweenRegenTicks_NothingChanges()
        {
            using var sim = Started();
            var hero = sim.HireInArena();
            TickToRegen(sim);
            Set(sim, hero, health: 40, mana: 30);

            sim.Tick(Interval - 1);
            Assert.That((HealthOf(sim, hero), ManaOf(sim, hero)), Is.EqualTo((40, 30)));

            sim.Tick();
            Assert.That((HealthOf(sim, hero), ManaOf(sim, hero)), Is.EqualTo((41, 31)), "the next step");
        }

        [Test]
        public void Fraction_Carried()
        {
            var content = new TestContent().Create();
            var warrior = content.Classes.Find(c => c.Key == "warrior");
            warrior.BaseStats.MaxHp = 105;
            warrior.BaseStats.MaxMana = 105;
            using var sim = Started(content);
            var hero = sim.HireInArena();
            Set(sim, hero, health: 10, mana: 20);

            TickToRegen(sim);
            Assert.That(sim.EntityManager.GetComponentData<Mana>(hero), Is.EqualTo(new Mana { Current = 21, Fraction = 5 }));
            Assert.That(sim.EntityManager.HealthInHundredths(hero), Is.EqualTo(1105));

            sim.Tick(19 * Interval);
            Assert.That((HealthOf(sim, hero), ManaOf(sim, hero)), Is.EqualTo((31, 41)), "20 steps of 1.05");
            Assert.That(sim.EntityManager.GetComponentData<Mana>(hero).Fraction, Is.EqualTo(0));
        }

        [Test]
        public void NeverAboveMax_FractionDropped()
        {
            using var sim = Started();
            var hero = sim.HireInArena();
            Set(sim, hero, health: 99, mana: 99, fraction: 50);

            TickToRegen(sim);

            AssertFull();
            Assert.That(Heals(sim)[0].Points(), Is.EqualTo(1));

            // Healed to full with a fraction left.
            Set(sim, hero, health: 100, mana: 100, fraction: 50);
            sim.EntityManager.SetHealth(hero, 100);
            sim.Tick(Interval);

            AssertFull();
            Assert.That(Heals(sim), Is.Empty, "nothing regained");

            void AssertFull()
            {
                Assert.That(HealthOf(sim, hero), Is.EqualTo(100));
                Assert.That(sim.EntityManager.GetComponentData<Mana>(hero), Is.EqualTo(new Mana { Current = 100 }));
            }
        }

        [Test]
        public void InCombat_StillRegenerates()
        {
            var content = new TestContent().Create();
            // It outlives the fight.
            content.Enemies.Find(enemy => enemy.Key == "rat").Stats.MaxHp = 100_000;
            using var sim = new SimTestWorld(content, ticks: 1);
            SetShares(sim, 10);
            var hero = sim.HireInArena();
            sim.SpawnEnemy("rat", "arena", sim.LocalPosition(hero) + new float2(1f, 0f));
            sim.Tick(Interval / 2);
            Set(sim, hero, health: 60, mana: 30);
            uint toRegen = Interval - sim.CurrentTick % Interval;
            int hits = 0;
            for (uint i = 0; i < toRegen; i++)
            {
                sim.Tick();
                hits += sim.CountEntitiesWith<HitEvent>();
            }

            Assert.That(hits, Is.GreaterThan(0), "precondition: they fight");
            Assert.That(ManaOf(sim, hero), Is.EqualTo(31));
            // The rat may take more than the step gives: its event says what came back.
            Assert.That(Heals(sim).Select(heal => (heal.Target, heal.Points(), heal.IsRegeneration)), Is.EqualTo(new[] { (hero, 1, true) }));
        }

        /// <summary>A character marked dead keeps its unit until the tick's rewards: nothing comes back to it.</summary>
        [Test]
        public void Dead_No()
        {
            using var sim = Started();
            var hero = sim.HireInArena();
            sim.Tick((int)(Interval - 1 - sim.CurrentTick % Interval));
            Set(sim, hero, health: 0, mana: 30);
            sim.EntityManager.SetComponentEnabled<Dead>(hero, true);
            // Without them it stays a unit marked dead through the regeneration step.
            sim.DisableSystem<Pit.Sim.Progression.CharacterDeathSystem>();

            sim.Tick();

            Assert.That(sim.CurrentTick % Interval, Is.EqualTo(0), "precondition: a regeneration step");
            Assert.That((HealthOf(sim, hero), ManaOf(sim, hero)), Is.EqualTo((0, 30)));
        }

        [Test]
        public void Enemy_No()
        {
            using var sim = Started();
            sim.HireInArena();
            var rat = sim.SpawnEnemy("rat", "arena", new float2(8.5f, 8.5f));
            sim.EntityManager.SetHealth(rat, 10);

            sim.Tick(2 * Interval);

            Assert.That(HealthOf(sim, rat), Is.EqualTo(10));
        }

        [Test]
        public void HealEvent_IsRegeneration()
        {
            using var sim = Started();
            var hero = sim.HireInArena();
            Set(sim, hero, health: 40, mana: 30);

            TickToRegen(sim);

            var events = Heals(sim);
            Assert.That(events, Has.Length.EqualTo(1), "health only: mana has an event of its own");
            Assert.That((events[0].Target, events[0].Points(), events[0].IsRegeneration), Is.EqualTo((hero, 1, true)));
            Assert.That(events[0].LocationIndex, Is.EqualTo(sim.EntityManager.GetSharedComponent<LocationId>(hero).Index));
            Assert.That(events[0].Position, Is.EqualTo(sim.EntityManager.GetComponentData<LocalTransform>(hero).Position.xy));

            sim.RequestHeal(hero, 5);
            sim.Tick();

            events = Heals(sim);
            Assert.That(events, Has.Length.EqualTo(1));
            Assert.That((events[0].Points(), events[0].IsRegeneration), Is.EqualTo((5, false)), "a heal is no regeneration");
        }

        /// <summary>Mana's own event, also with nothing to heal; none for a part of a point.</summary>
        [Test]
        public void ManaEvent_IsRegeneration()
        {
            using var sim = Started();
            var hero = sim.HireInArena();
            Set(sim, hero, health: 100, mana: 30);

            TickToRegen(sim);

            var gained = Manas(sim).Single();
            Assert.That((gained.Target, gained.Amount, gained.IsRegeneration), Is.EqualTo((hero, 1, true)));
            Assert.That(gained.LocationIndex, Is.EqualTo(sim.EntityManager.GetSharedComponent<LocationId>(hero).Index));
            Assert.That(gained.Position, Is.EqualTo(sim.EntityManager.GetComponentData<LocalTransform>(hero).Position.xy));
            Assert.That(Heals(sim), Is.Empty);

            SetShares(sim, 5);
            sim.EntityManager.SetComponentEnabled<StatsDirty>(hero, true);
            sim.Tick(Interval);
            Assert.That(sim.EntityManager.GetComponentData<Mana>(hero), Is.EqualTo(new Mana { Current = 31, Fraction = 50 }), "precondition: half a point");
            Assert.That(Manas(sim), Is.Empty);
        }

        /// <summary>Half a point a step: the event comes when a whole one is regained.</summary>
        [Test]
        public void LessThanOnePoint_NoEventUntilAWholeOne()
        {
            using var sim = Started(permille: 5);
            var hero = sim.HireInArena();
            Set(sim, hero, health: 40, mana: 30);

            TickToRegen(sim);
            Assert.That(sim.EntityManager.HealthInHundredths(hero), Is.EqualTo(4050));
            Assert.That(Heals(sim), Is.Empty);

            sim.Tick(Interval);
            Assert.That(HealthOf(sim, hero), Is.EqualTo(41));
            Assert.That(Heals(sim), Has.Length.EqualTo(1));
        }

        /// <summary>What a hit left counts too: a step adds its hundredths, and the event the whole points passed.</summary>
        [Test]
        public void Health_StepToTheHundredth()
        {
            using var sim = Started(permille: 15);
            var hero = sim.HireInArena();
            sim.EntityManager.SetComponentData(hero, new Health { Current = 4037 });

            TickToRegen(sim);
            Assert.That(sim.EntityManager.HealthInHundredths(hero), Is.EqualTo(4187));
            Assert.That(Heals(sim).Single().Amount, Is.EqualTo(100), "from 40 to 41");

            sim.Tick(Interval);
            Assert.That(sim.EntityManager.HealthInHundredths(hero), Is.EqualTo(4337));
            Assert.That(Heals(sim).Single().Amount, Is.EqualTo(200), "from 41 to 43");
        }

        /// <summary>Full health and mana, and more health than the maximum: a step writes nothing, so nothing downstream sees a change.</summary>
        [Test]
        public void NothingToRegain_WritesNothing()
        {
            using var sim = Started();
            var hero = sim.HireInArena();
            Set(sim, hero, health: 1000, mana: 100);
            sim.Tick();
            var before = (Version<Health>(sim, hero), Version<Mana>(sim, hero));

            TickToRegen(sim);

            Assert.That((Version<Health>(sim, hero), Version<Mana>(sim, hero)), Is.EqualTo(before));
            Assert.That(HealthOf(sim, hero), Is.EqualTo(1000), "never cut");
        }

        [TestCase(0u, true)]
        [TestCase(1u, false)]
        [TestCase(49u, false)]
        [TestCase(50u, true)]
        [TestCase(75u, false)]
        [TestCase(100u, true)]
        public void IsRegenTick_DivisibleByInterval(uint tick, bool expected)
        {
            Assert.That(new TestConfig().CreateRegenRules().IsRegenTick(tick), Is.EqualTo(expected));
        }

        [TestCase(10, 60, 105, 11, 65)]
        [TestCase(10, 60, 40, 11, 0)]
        [TestCase(10, 60, -40, 10, 20)]
        [TestCase(10, 60, -100, 9, 60)]
        [TestCase(10, 60, -2000, 0, 0)]
        [TestCase(10, 60, -1060, 0, 0)]
        [TestCase(99, 60, 105, 100, 0)]
        [TestCase(99, 60, 40, 100, 0)]
        [TestCase(10, 60, int.MaxValue, 100, 0)]
        [TestCase(10, 60, int.MinValue, 0, 0)]
        public void Change_ClampedAndCarried(int current, int fraction, int hundredths, int expected, int expectedFraction)
        {
            var changed = new TestConfig().CreateRegenRules().Change(new Mana { Current = current, Fraction = fraction }, hundredths, 100);

            Assert.That(changed, Is.EqualTo(new Mana { Current = expected, Fraction = expectedFraction }));
        }

        /// <summary>A use's cost goes through the same rule: the hundredths stay, and what isn't there can't be taken.</summary>
        [TestCase(40, 30, 12, 28, 30)]
        [TestCase(12, 30, 12, 0, 30)]
        [TestCase(12, 0, 12, 0, 0)]
        [TestCase(100, 0, 8, 92, 0)]
        [TestCase(5, 50, 8, 0, 0)]
        [TestCase(5, 50, int.MaxValue, 0, 0)]
        public void Spend_WholePoints_FractionKept(int current, int fraction, int points, int expected, int expectedFraction)
        {
            var left = new TestConfig().CreateRegenRules().Spend(new Mana { Current = current, Fraction = fraction }, points, 100);

            Assert.That(left, Is.EqualTo(new Mana { Current = expected, Fraction = expectedFraction }));
        }

        /// <summary>Mana that comes back in whole points (a potion) goes through the same rule: the hundredths stay, dropped at the maximum.</summary>
        [TestCase(40, 30, 12, 52, 30)]
        [TestCase(88, 30, 12, 100, 0)]
        [TestCase(88, 0, 11, 99, 0)]
        [TestCase(100, 0, 12, 100, 0)]
        [TestCase(5, 50, int.MaxValue, 100, 0)]
        public void Restore_WholePoints_FractionKept(int current, int fraction, int points, int expected, int expectedFraction)
        {
            var restored = new TestConfig().CreateRegenRules().Restore(new Mana { Current = current, Fraction = fraction }, points, 100);

            Assert.That(restored, Is.EqualTo(new Mana { Current = expected, Fraction = expectedFraction }));
        }

        /// <summary>A sleeping toggle wakes from 30% of the maximum on; the hundredths don't count.</summary>
        [TestCase(29, 99, 100, false)]
        [TestCase(30, 0, 100, true)]
        [TestCase(31, 0, 105, false)]
        [TestCase(32, 0, 105, true)]
        [TestCase(0, 0, 100, false)]
        [TestCase(644245094, 0, int.MaxValue, false)]
        [TestCase(644245095, 0, int.MaxValue, true)]
        public void CanWakeToggle_AtShareOfMax(int current, int fraction, int maxMana, bool expected)
        {
            Assert.That(new TestConfig().CreateRegenRules().CanWakeToggle(new Mana { Current = current, Fraction = fraction }, maxMana), Is.EqualTo(expected));
        }

        /// <summary>A drain is taken whole or not at all, and CanPayDrain tells which before.</summary>
        [TestCase(10, 60, 100, 50, true, 10, 10)]
        [TestCase(0, 50, 100, 50, true, 0, 0)]
        [TestCase(0, 49, 100, 50, false, 0, 49)]
        [TestCase(1, 24, 100, 125, false, 1, 24)]
        [TestCase(1, 25, 100, 125, true, 0, 0)]
        [TestCase(0, 0, 100, 0, true, 0, 0)]
        [TestCase(40, 30, 100, 0, true, 40, 30)]
        [TestCase(0, 0, 0, 0, true, 0, 0)]
        [TestCase(int.MaxValue, 0, int.MaxValue, 50, true, int.MaxValue - 1, 50)]
        [TestCase(int.MaxValue, 0, int.MaxValue, int.MaxValue, true, 2126008810, 53)]
        public void TryDrain_WholeOrNothing(int current, int fraction, int maxMana, int drain, bool expected, int left, int leftFraction)
        {
            var mana = new Mana { Current = current, Fraction = fraction };
            var rules = new TestConfig().CreateRegenRules();

            Assert.That(rules.CanPayDrain(mana, drain), Is.EqualTo(expected));
            Assert.That(rules.TryDrain(ref mana, drain, maxMana), Is.EqualTo(expected));
            Assert.That(mana, Is.EqualTo(new Mana { Current = left, Fraction = leftFraction }));
        }

        private SimTestWorld Started(ContentDefinitions? content = null, int permille = 10)
        {
            var sim = new SimTestWorld(content, decisions: false, ticks: 1);
            try
            {
                SetShares(sim, permille);
                return sim;
            }
            catch
            {
                // The test's using never runs for a helper that did not return.
                sim.Dispose();
                throw;
            }
        }

        private void SetShares(SimTestWorld sim, int permille)
        {
            var rules = sim.GetSingleton<StatRules>();
            rules.HpRegenPermille = permille;
            rules.ManaRegenPermille = permille;
            sim.SetSingleton(rules);
        }

        /// <summary>Ticks up to and through the next regeneration step.</summary>
        private void TickToRegen(SimTestWorld sim)
        {
            sim.Tick((int)(Interval - sim.CurrentTick % Interval));
        }

        private void Set(SimTestWorld sim, Entity hero, int health, int mana, int fraction = 0)
        {
            sim.EntityManager.SetComponentData(hero, new Health { Current = PointReads.Hundredths(health) + fraction });
            sim.EntityManager.SetComponentData(hero, new Mana { Current = mana, Fraction = fraction });
        }

        private int HealthOf(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.HealthOf(unit);
        }

        private int ManaOf(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<Mana>(unit).Current;
        }

        private HealEvent[] Heals(SimTestWorld sim)
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<HealEvent>());
            using var events = query.ToComponentDataArray<HealEvent>(Allocator.Temp);
            return events.ToArray();
        }

        private ManaEvent[] Manas(SimTestWorld sim)
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ManaEvent>());
            using var events = query.ToComponentDataArray<ManaEvent>(Allocator.Temp);
            return events.ToArray();
        }

        private uint Version<T>(SimTestWorld sim, Entity unit) where T : unmanaged, IComponentData
        {
            var handle = sim.EntityManager.GetComponentTypeHandle<T>(true);
            return sim.EntityManager.GetChunk(unit).GetChangeVersion(ref handle);
        }
    }
}
