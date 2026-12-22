using System.Linq;
using NUnit.Framework;
using Pit.Sim.Core;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Stats
{
    /// <summary>When a character has mana and how much: full on every arrival in a location, cut to a lower maximum, gone with its unit.</summary>
    public sealed class ManaTests
    {
        [Test]
        public void Arrival_Full()
        {
            using var sim = new SimTestWorld(decisions: false);
            var hero = sim.Hire("a", "warrior");
            Assert.That(sim.EntityManager.HasComponent<Mana>(hero), Is.False, "no unit in the village");
            sim.SetLevel(hero, 3);
            sim.Tick();

            sim.SendGroup(sim.CreateGroup(hero), "arena");

            Assert.That(ManaOf(sim, hero), Is.EqualTo(new Mana { Current = 110 }), "the maximum of its level: 100 + 5 * 2");
        }

        [Test]
        public void Rejoin_Full()
        {
            using var sim = new SimTestWorld(decisions: false);
            var heroes = SendPair(sim);
            var config = sim.GetSingleton<SimConfig>();
            config.RejoinDelayTicks = 0;
            sim.SetSingleton(config);
            SetMana(sim, heroes[0], 5);
            sim.RequestDamage(heroes[0], 1000);
            sim.Tick();

            sim.Rejoin(GroupOf(sim, heroes[0]));

            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(ManaOf(sim, heroes[0]).Current, Is.EqualTo(100));
        }

        /// <summary>The debug panel's heal fills mana too, and a group that lacks only mana isn't whole yet.</summary>
        [Test]
        public void HealGroup_Full()
        {
            using var sim = new SimTestWorld(decisions: false);
            var heroes = SendPair(sim);
            var group = GroupOf(sim, heroes[0]);
            SetMana(sim, heroes[0], 5, fraction: 40);

            sim.Queue(new HealGroupRequest { Group = group });
            sim.Tick();

            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(heroes.Select(hero => ManaOf(sim, hero)), Is.All.EqualTo(new Mana { Current = 100 }));

            sim.Queue(new HealGroupRequest { Group = group });
            sim.Tick();
            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { "Everyone is whole." }));
        }

        [Test]
        public void MaxManaDrops_ManaCut()
        {
            using var sim = new SimTestWorld(decisions: false);
            var hero = sim.HireInArena();

            ChangeMaxMana(sim, hero, -40);
            Assert.That(ManaOf(sim, hero), Is.EqualTo(new Mana { Current = 60 }));

            SetMana(sim, hero, 40, fraction: 25);
            ChangeMaxMana(sim, hero, -10);
            Assert.That(ManaOf(sim, hero), Is.EqualTo(new Mana { Current = 40, Fraction = 25 }), "still under the maximum of 50: untouched");

            ChangeMaxMana(sim, hero, -10);
            Assert.That(ManaOf(sim, hero), Is.EqualTo(new Mana { Current = 40 }), "exactly the maximum of 40: full, so without a fraction");
        }

        [Test]
        public void MaxManaRises_ManaStays()
        {
            using var sim = new SimTestWorld(decisions: false);
            var hero = sim.HireInArena();
            SetMana(sim, hero, 50, fraction: 25);

            ChangeMaxMana(sim, hero, 40);

            Assert.That(sim.EntityManager.GetComponentData<FinalStats>(hero).Value.MaxMana, Is.EqualTo(140), "precondition");
            Assert.That(ManaOf(sim, hero), Is.EqualTo(new Mana { Current = 50, Fraction = 25 }));
        }

        [Test]
        public void Leaves_NoMana()
        {
            using var sim = new SimTestWorld(decisions: false);
            var heroes = SendPair(sim);

            sim.RequestDamage(heroes[0], 1000);
            sim.Tick();
            AssertNoMana(sim, heroes[0], "fallen");

            sim.Recall(GroupOf(sim, heroes[1]));
            AssertNoMana(sim, heroes[1], "back in the village");
        }

        private void AssertNoMana(SimTestWorld sim, Entity character, string why)
        {
            Assert.That(sim.EntityManager.HasComponent<Mana>(character), Is.False, why);
            Assert.That(sim.EntityManager.HasComponent<HealthRegen>(character), Is.False, why);
        }

        private Entity[] SendPair(SimTestWorld sim)
        {
            var heroes = new[] { sim.Hire("a", "warrior"), sim.Hire("b", "warrior") };
            sim.SendGroup(sim.CreateGroup(heroes), "arena");
            return heroes;
        }

        private Entity GroupOf(SimTestWorld sim, Entity character)
        {
            return sim.EntityManager.GetComponentData<GroupMember>(character).Group;
        }

        private void ChangeMaxMana(SimTestWorld sim, Entity character, int flat)
        {
            sim.EntityManager.GetBuffer<StatModifier>(character).Add(new StatModifier { Stat = StatType.MaxMana, Flat = flat });
            sim.EntityManager.SetComponentEnabled<StatsDirty>(character, true);
            sim.Tick();
        }

        private void SetMana(SimTestWorld sim, Entity character, int current, int fraction = 0)
        {
            sim.EntityManager.SetComponentData(character, new Mana { Current = current, Fraction = fraction });
        }

        private Mana ManaOf(SimTestWorld sim, Entity character)
        {
            return sim.EntityManager.GetComponentData<Mana>(character);
        }
    }
}
