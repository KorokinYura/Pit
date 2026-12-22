using NUnit.Framework;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Skills
{
    /// <summary>The two thresholds of a character's autobattle (heal 50, mana 30 at the hire) and the one request that sets them.</summary>
    public sealed class ThresholdTests
    {
        [Test]
        public void SetThreshold_Mana_LeavesHeal()
        {
            using var sim = new SimTestWorld(decisions: false);
            var hero = sim.Hire("a", "warrior");
            Assert.That(ThresholdsOf(sim, hero), Is.EqualTo((50, 30)), "the config's");

            sim.SetManaThreshold(hero, 45);
            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(ThresholdsOf(sim, hero), Is.EqualTo((50, 45)));

            sim.SetHealThreshold(hero, 70);
            Assert.That(ThresholdsOf(sim, hero), Is.EqualTo((70, 45)), "and the other way round");

            sim.SetManaThreshold(hero, 0);
            Assert.That(ThresholdsOf(sim, hero), Is.EqualTo((70, 0)), "0 is a value: never");
        }

        [Test]
        public void SetThreshold_OutOfRange_Refused()
        {
            using var sim = new SimTestWorld(decisions: false);
            var hero = sim.Hire("a", "warrior");

            sim.SetManaThreshold(hero, 101);
            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { "The mana threshold must be 0…100." }));
            sim.SetManaThreshold(hero, -1);
            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { "The mana threshold must be 0…100." }));
            sim.SetManaThreshold(sim.Stash, 30);
            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { "Only a character has a mana threshold." }));

            Assert.That(ThresholdsOf(sim, hero), Is.EqualTo((50, 30)));
        }

        [Test]
        public void SetThreshold_UnknownKind_Refused()
        {
            using var sim = new SimTestWorld(decisions: false);
            var hero = sim.Hire("a", "warrior");

            Queue(sim, hero, (ThresholdKind)5, 60);
            sim.Tick();

            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { "Unknown threshold." }));
            Assert.That(ThresholdsOf(sim, hero), Is.EqualTo((50, 30)));
        }

        /// <summary>Whatever order they were asked in, the highest of a kind wins, and the kinds don't mix.</summary>
        [Test]
        public void SetThreshold_SeveralInOneTick_HighestOfEachKindWins()
        {
            using var sim = new SimTestWorld(decisions: false);
            var hero = sim.Hire("a", "warrior");

            Queue(sim, hero, ThresholdKind.Mana, 60);
            Queue(sim, hero, ThresholdKind.Heal, 90);
            Queue(sim, hero, ThresholdKind.Mana, 10);
            Queue(sim, hero, ThresholdKind.Heal, 20);
            sim.Tick();

            Assert.That(ThresholdsOf(sim, hero), Is.EqualTo((90, 60)));
        }

        private void Queue(SimTestWorld sim, Entity character, ThresholdKind kind, int percent)
        {
            var request = sim.EntityManager.CreateEntity();
            sim.EntityManager.AddComponentData(request, new SetThresholdRequest { Character = character, Kind = kind, Percent = percent });
        }

        private (int Heal, int Mana) ThresholdsOf(SimTestWorld sim, Entity character)
        {
            return (sim.EntityManager.GetComponentData<HealThreshold>(character).Percent, sim.EntityManager.GetComponentData<ManaThreshold>(character).Percent);
        }
    }
}
