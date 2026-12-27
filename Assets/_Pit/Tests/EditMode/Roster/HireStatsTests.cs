using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Roster
{
    /// <summary>What a hire of a class will have is what a hired one has.</summary>
    public sealed class HireStatsTests
    {
        [Test]
        public void EveryShippedClass_AsItsHire()
        {
            var definitions = new ShippedContent().Create();
            using var sim = new SimTestWorld(definitions, decisions: false);
            sim.Hire("starter", "warrior");
            Assert.That(definitions.Classes, Has.Count.GreaterThan(1), "precondition");
            foreach (var definition in definitions.Classes)
            {
                AssertAsHired(sim, definition.Key);
            }
        }

        /// <summary>The weapon's attack, an item's base stat and the class's own: each counts once.</summary>
        [Test]
        public void StartingGear_Counts()
        {
            var definitions = new TestContent().Create();
            var warrior = definitions.Classes.Find(entry => entry.Key == "warrior");
            warrior.StartingGear.AddRange(new[] { "rusty_sword", "leather_cap" });
            warrior.CharacterStats.Vitality = 40;
            definitions.Items.Find(item => item.Key == "leather_cap").Modifiers.Add(new StatModifier { Stat = StatType.Strength, Flat = 10 });
            using var sim = new SimTestWorld(definitions, decisions: false);

            var stats = StatsOf(sim, "warrior");

            Assert.That((stats.BaseStats.Strength, stats.BaseStats.Vitality), Is.EqualTo((40, 40)));
            Assert.That(stats.Final.Attack, Is.EqualTo(1950), "the sword's 15 and 10 points of Strength, 3% each");
            AssertAsHired(sim, "warrior");
        }

        private void AssertAsHired(SimTestWorld sim, string key)
        {
            var stats = StatsOf(sim, key);
            var hero = sim.Hire($"the {key}", key);
            Assert.That(hero, Is.Not.EqualTo(Entity.Null), $"precondition: {key}");
            sim.Tick();

            Assert.That(sim.EntityManager.GetComponentData<HeldWeapons>(hero).MainHand.IsWeapon, Is.True, $"precondition: {key} starts with a weapon");
            Assert.That(stats.Final, Is.EqualTo(sim.EntityManager.GetComponentData<FinalStats>(hero).Value), key);
            var modifiers = sim.EntityManager.GetBuffer<StatModifier>(hero, true);
            var classStats = sim.EntityManager.GetComponentData<CharacterStats>(hero).Value;
            Assert.That(stats.BaseStats, Is.EqualTo(sim.GetSingleton<StatRules>().CalculateCharacterStats(classStats, modifiers)), key);
        }

        private HireStats StatsOf(SimTestWorld sim, string key)
        {
            var content = sim.GetSingleton<ContentDatabase>().Blob;
            return new HireStats(ref content.Value.Classes[content.Value.FindClass(new ContentId(key))], ref content.Value, sim.GetSingleton<LevelingRules>(), sim.GetSingleton<StatRules>());
        }
    }
}
