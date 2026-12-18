using System.Linq;
using NUnit.Framework;
using Pit.Authoring;
using Pit.Sim.Core;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Tests.Progression
{
    /// <summary>The debug panel's experience request: a test tool that adds experience to a character anywhere.</summary>
    public sealed class GiveXpTests
    {
        [Test]
        public void GiveXp_LevelsUpSameTick_BaseStatsFollow_FinalStatsNextTick()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");

            // 100 to level 2, 300 more to level 3.
            Give(sim, hero, 450);

            Assert.That(Reasons(sim), Is.Empty);
            AssertProgress(sim, hero, 3, 50);
            Assert.That(sim.EntityManager.GetComponentData<BaseStats>(hero).Value.MaxHp, Is.EqualTo(120), "the base stats follow at once");
            Assert.That(sim.EntityManager.GetComponentData<FinalStats>(hero).Value.MaxHp, Is.EqualTo(100), "the final stats not yet");
            Assert.That(sim.CountEntitiesWith<GiveXpRequest>(), Is.EqualTo(0), "the request is used up");

            sim.Tick();
            Assert.That(sim.EntityManager.GetComponentData<FinalStats>(hero).Value.MaxHp, Is.EqualTo(120));
            AssertProgress(sim, hero, 3, 50);
        }

        [Test]
        public void GiveXp_TwiceInTick_BothAdded()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");

            sim.Queue(new GiveXpRequest { Character = hero, Amount = 30 });
            sim.Queue(new GiveXpRequest { Character = hero, Amount = 40 });
            sim.Tick();

            Assert.That(Reasons(sim), Is.Empty);
            AssertProgress(sim, hero, 1, 70);
        }

        [Test]
        public void GiveXp_DeadCharacter_AndInHub_Works()
        {
            using var sim = new SimTestWorld(decisions: false);
            var dead = sim.CreateDeadMember();
            var inHub = sim.Hire("c", "warrior");

            sim.Queue(new GiveXpRequest { Character = dead, Amount = 110 });
            sim.Queue(new GiveXpRequest { Character = inHub, Amount = 20 });
            sim.Tick();

            Assert.That(Reasons(sim), Is.Empty);
            AssertProgress(sim, dead, 2, 10);
            AssertProgress(sim, inHub, 1, 20);
            AssertProgress(sim, sim.FindCharacter("b"), 1, 0);
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(dead), Is.True, "still dead");
        }

        [Test]
        public void GiveXp_ZeroOrNegative_MissingCharacter_Rejected()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");

            Give(sim, hero, 0);
            Assert.That(Reasons(sim), Is.EqualTo(new[] { "Invalid experience amount." }), "zero");

            Give(sim, hero, -5);
            Assert.That(Reasons(sim), Is.EqualTo(new[] { "Invalid experience amount." }), "negative");

            Give(sim, Entity.Null, 5);
            Assert.That(Reasons(sim), Is.EqualTo(new[] { "The character doesn't exist." }), "no character");

            Give(sim, sim.Stash, 5);
            Assert.That(Reasons(sim), Is.EqualTo(new[] { "The character doesn't exist." }), "the stash is not a character");

            AssertProgress(sim, hero, 1, 0);
            Assert.That(sim.CountEntitiesWith<GiveXpRequest>(), Is.EqualTo(0), "every request is used up");
        }

        [Test]
        public void GiveXp_AboveMaxAmount_Rejected_AtMax_NoOverflowOfLevelOrStats()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");

            Give(sim, hero, GiveXpRules.MaxAmount + 1);
            Assert.That(Reasons(sim), Is.EqualTo(new[] { "Invalid experience amount." }));
            Give(sim, hero, long.MaxValue);
            Assert.That(Reasons(sim), Is.EqualTo(new[] { "Invalid experience amount." }));
            AssertProgress(sim, hero, 1, 0);

            var rules = sim.GetSingleton<LevelingRules>();
            for (int given = 1; given <= 10; given++)
            {
                Give(sim, hero, GiveXpRules.MaxAmount);

                Assert.That(Reasons(sim), Is.Empty);
                var character = sim.EntityManager.GetComponentData<Character>(hero);
                Assert.That(new XpTotals(rules).Of(character), Is.EqualTo(given * GiveXpRules.MaxAmount), "nothing lost");
                Assert.That(character.Xp, Is.InRange(0L, rules.CalculateXpToNextLevel(character.Level) - 1), "every level is taken");
                Assert.That(character.Level, Is.InRange(100, 1000));
                Assert.That(sim.EntityManager.GetComponentData<BaseStats>(hero).Value.MaxHp, Is.EqualTo(100 + 10 * (character.Level - 1)));
            }
        }

        /// <summary>The limit is of the order of the experience from level 1 to level 100 in the shipped game.</summary>
        [Test]
        public void MaxAmount_CoversLevel100_OfTheShippedLeveling()
        {
            using var subscene = new SimulationSubscene();
            var rules = subscene.Find<SimConfigAuthoring>().CreateLevelingRules();

            long toLevel100 = new XpTotals(rules).Of(new Character { Level = 100 });

            Assert.That(GiveXpRules.MaxAmount, Is.InRange(toLevel100, 2 * toLevel100));
        }

        private void Give(SimTestWorld sim, Entity character, long amount)
        {
            sim.Queue(new GiveXpRequest { Character = character, Amount = amount });
            sim.Tick();
        }

        private void AssertProgress(SimTestWorld sim, Entity character, int level, long xp)
        {
            var data = sim.EntityManager.GetComponentData<Character>(character);
            Assert.That((data.Level, data.Xp), Is.EqualTo((level, xp)));
        }

        /// <summary>The reasons of this tick's rejections.</summary>
        private string[] Reasons(SimTestWorld sim)
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<CommandRejectedEvent>());
            using var events = query.ToComponentDataArray<CommandRejectedEvent>(Allocator.Temp);
            return events.ToArray().Select(rejection => rejection.Reason.ToString()).ToArray();
        }
    }
}
