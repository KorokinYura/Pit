using System.Linq;
using NUnit.Framework;
using Pit.Presentation;
using Pit.Presentation.Roster;
using Pit.Sim.Combat;
using Pit.Sim.Progression;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Tests.Combat
{
    /// <summary>Health and damage count to the hundredth of a point; every number here is in hundredths.</summary>
    public sealed class HundredthsTests
    {
        [Test]
        public void Hit_TakesItsHundredths()
        {
            using var sim = HeroInArena(out var hero, 10000);

            Damage(sim, hero, 1635);

            Assert.That(HealthOf(sim, hero), Is.EqualTo(8365));
            Assert.That(Events<HitEvent>(sim).Single().Amount, Is.EqualTo(1635));
            Assert.That(default(ShownPoints).Amount(1635), Is.EqualTo(16));
        }

        [Test]
        public void ThirtyHundredthsLeft_LivesAndShowsOne()
        {
            using var sim = HeroInArena(out var hero, 1665);

            Damage(sim, hero, 1635);

            Assert.That(HealthOf(sim, hero), Is.EqualTo(30));
            Assert.That(sim.EntityManager.IsComponentEnabled<Dead>(hero), Is.False);
            Assert.That(new CharacterHealth(sim.World).Read(hero), Is.EqualTo((1, 100, false)));
        }

        [TestCase(1634, false)]
        [TestCase(1635, true)]
        public void Kill_ToTheHundredth(int damage, bool isKilled)
        {
            using var sim = HeroInArena(out var hero, 1635);

            Damage(sim, hero, damage);

            Assert.That(sim.EntityManager.IsComponentEnabled<Dead>(hero), Is.EqualTo(isKilled));
        }

        [Test]
        public void HealToFull_RestoresOnlyWhatIsMissing()
        {
            using var sim = HeroInArena(out var hero, 9970);

            Heal(sim, hero, 500);

            Assert.That(HealthOf(sim, hero), Is.EqualTo(10000));
            Assert.That(Events<HealEvent>(sim).Single().Amount, Is.EqualTo(30));

            Heal(sim, hero, 500);
            Assert.That(Events<HealEvent>(sim), Is.Empty, "nothing was missing");
        }

        /// <summary>A hundredth above the share it heals itself below it doesn't; its share is 40%.</summary>
        [TestCase(3999, true)]
        [TestCase(4000, false)]
        public void HealThreshold_ToTheHundredth(int health, bool isHealed)
        {
            using var sim = new SimTestWorld();
            var hero = sim.HireInArena();
            sim.EntityManager.SetComponentData(hero, new HealThreshold { Percent = 40 });
            sim.Give(hero, "heal_potion", 1);
            sim.SetSkillBarSlot(hero, 0, null, "heal_potion", true);
            sim.EntityManager.SetComponentData(hero, new Health { Current = health });

            sim.Tick(3);

            Assert.That(sim.CountOf(hero, "heal_potion"), Is.EqualTo(isHealed ? 0 : 1));
        }

        [Test]
        public void LargestHealth_NothingOverflows()
        {
            using var sim = HeroInArena(out var hero, 10000);
            var stats = sim.EntityManager.GetComponentData<BaseStats>(hero);
            stats.Value.MaxHp = int.MaxValue;
            sim.EntityManager.SetComponentData(hero, stats);
            sim.EntityManager.SetComponentEnabled<StatsDirty>(hero, true);
            var shares = sim.GetSingleton<StatRules>();
            shares.HpRegenPermille = 1000;
            sim.SetSingleton(shares);
            sim.Tick();
            Assert.That(sim.EntityManager.GetComponentData<FinalStats>(hero).Value.MaxHp, Is.EqualTo(int.MaxValue));

            Heal(sim, hero, int.MaxValue);
            Assert.That(HealthOf(sim, hero), Is.EqualTo(int.MaxValue));

            Damage(sim, hero, 100);
            sim.Tick(sim.GetSingleton<RegenRules>().IntervalTicks);
            Assert.That(HealthOf(sim, hero), Is.EqualTo(int.MaxValue), "regenerated");
            Assert.That(new CharacterHealth(sim.World).Read(hero), Is.EqualTo((21474837, 21474837, false)));

            Damage(sim, hero, int.MaxValue);
            Assert.That(HealthOf(sim, hero), Is.EqualTo(0));
        }

        /// <summary>An enemy acts before its stats are first counted: they are in hundredths from its first tick on.</summary>
        [Test]
        public void Enemy_StartsInHundredths()
        {
            using var sim = new SimTestWorld(decisions: false);
            sim.HireInArena();
            var rat = sim.SpawnEnemy("rat", "arena", new Unity.Mathematics.float2(8.5f, 8.5f));

            var spawned = sim.EntityManager.GetComponentData<FinalStats>(rat).Value;
            Assert.That((spawned.MaxHp, spawned.Attack, HealthOf(sim, rat)), Is.EqualTo((3000, 600, 3000)));

            sim.Tick();
            Assert.That(sim.EntityManager.GetComponentData<FinalStats>(rat).Value, Is.EqualTo(spawned));
        }

        private SimTestWorld HeroInArena(out Entity hero, int health)
        {
            var sim = new SimTestWorld(decisions: false);
            try
            {
                sim.DisableSystem<CharacterDeathSystem>();
                hero = sim.HireInArena();
                sim.EntityManager.SetComponentData(hero, new Health { Current = health });
                return sim;
            }
            catch
            {
                // The test's using never runs for a helper that did not return.
                sim.Dispose();
                throw;
            }
        }

        private void Damage(SimTestWorld sim, Entity target, int amount)
        {
            sim.EntityManager.AddComponentData(sim.EntityManager.CreateEntity(), new DamageRequest { Target = target, Amount = amount });
            sim.Tick();
        }

        private void Heal(SimTestWorld sim, Entity target, int amount)
        {
            sim.EntityManager.AddComponentData(sim.EntityManager.CreateEntity(), new HealRequest { Target = target, Amount = amount });
            sim.Tick();
        }

        private int HealthOf(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.HealthInHundredths(unit);
        }

        private T[] Events<T>(SimTestWorld sim) where T : unmanaged, IComponentData
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<T>());
            using var events = query.ToComponentDataArray<T>(Allocator.Temp);
            return events.ToArray();
        }
    }
}
