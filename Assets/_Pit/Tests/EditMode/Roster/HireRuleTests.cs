using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Economy;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Tests.Roster
{
    /// <summary>HireRule: the one answer the tavern window shows and HireCharacterSystem takes (Review Focus 1 of M5b).</summary>
    public sealed class HireRuleTests
    {
        private const int HireCost = 1000;

        /// <summary>
        /// Each step asks the rule with the world as it is, then sends the same hire: the hire happens exactly when the
        /// rule allows it, and a refusal says the rule's words. Free, then HireCost, a wallet one short, a non-starter
        /// first, and each other refusal.
        /// </summary>
        [Test]
        public void HireRule_EqualsWhatHireCharacterSystemTakes()
        {
            using var sim = new SimTestWorld();
            sim.SetSingleton(Rules());
            sim.Tick();
            var female = new Appearance { Body = BodyType.Female, Hair = new ContentId("hair_long"), Skin = new ContentId("skin_tan") };
            var bearded = female;
            bearded.Beard = new ContentId("beard_full");

            Step(sim, "a", "cleric", 0, HireCheck.NotStarter);
            Step(sim, "  ", "warrior", 0, HireCheck.NoName);
            Step(sim, "a", "wizard", 0, HireCheck.UnknownClass);
            Step(sim, "a", "warrior", 0, HireCheck.UnknownLook, bearded);
            Step(sim, "a", "warrior", 0, HireCheck.Allowed, female);
            Assert.That(sim.Gold, Is.EqualTo(0), "the free hire is free");
            Step(sim, "b", "cleric", HireCost - 1, HireCheck.NoGold);
            Assert.That(sim.Gold, Is.EqualTo(HireCost - 1), "a refusal pays nothing");
            Step(sim, "b", "cleric", HireCost, HireCheck.Allowed);
            Assert.That(sim.Gold, Is.EqualTo(0), "the next hire costs HireCost");
        }

        /// <summary>A new game may start with the archer (Yura, 2026-12-24): the shipped content's rule and its hire take it, for free.</summary>
        [Test]
        public void FirstCharacter_CanBeArcher()
        {
            using var sim = new SimTestWorld(new ShippedContent().Create());
            sim.SetSingleton(Rules());
            sim.Tick();

            Step(sim, "a", ArcherContent.Archer, 0, HireCheck.Allowed);
        }

        /// <summary>
        /// Decision 56: a chosen look with a hairstyle of the other body is refused by the rule and the hire alike, with
        /// UnknownLook's words; nothing is paid.
        /// </summary>
        [TestCase(BodyType.Male, "hair_long")]
        [TestCase(BodyType.Female, "hair_shaved")]
        public void Hire_ChosenLookHairOfOtherBody_RefusedNothingPaid(BodyType body, string hair)
        {
            using var sim = new SimTestWorld();
            sim.SetSingleton(Rules());
            sim.Hire("first", "warrior");
            var look = new Appearance { Body = body, Hair = new ContentId(hair), Skin = new ContentId("skin_tan") };

            Step(sim, "second", "warrior", HireCost, HireCheck.UnknownLook, look);
            Assert.That(sim.Gold, Is.EqualTo(HireCost), "a refusal pays nothing");
            Assert.That(sim.GetSingleton<CommandRejectedEvent>().Reason.ToString(), Is.EqualTo(RosterRefusals.UnknownLook));
        }

        [Test]
        public void Price_FreeWhileHiredBelowFreeHires()
        {
            var rules = Rules();
            rules.FreeHires = 2;

            Assert.That(rules.FreeHiresLeft(0, 0), Is.EqualTo(2));
            Assert.That(rules.FreeHiresLeft(1, 0), Is.EqualTo(1));
            Assert.That(rules.FreeHiresLeft(2, 0), Is.EqualTo(0));
            Assert.That(rules.FreeHiresLeft(5, 0), Is.EqualTo(0), "never below none");
            Assert.That(rules.CalculateHireCost(1, 0), Is.EqualTo(0), "free while a free hire is left");
            Assert.That(rules.CalculateHireCost(2, 0), Is.EqualTo(HireCost));
        }

        /// <summary>The wallet's count comes beside the config's, and one is enough for a free hire.</summary>
        [TestCase(0, 1, 2)]
        [TestCase(1, 1, 1)]
        [TestCase(1, 2, 2)]
        [TestCase(5, 1, 1)]
        [TestCase(5, 0, 0)]
        public void Price_FreeWithAFreeHireOfTheWallet(int hired, int freeHires, int left)
        {
            Assert.That(Rules().FreeHiresLeft(hired, freeHires), Is.EqualTo(left));
            Assert.That(Rules().CalculateHireCost(hired, freeHires), Is.EqualTo(left > 0 ? 0 : HireCost));
        }

        private void Step(SimTestWorld sim, string name, string classKey, long gold, HireCheck expected, Appearance? look = null)
        {
            sim.Gold = gold;
            int hiredBefore = sim.CountEntitiesWith<Character>();
            var content = sim.GetSingleton<ContentDatabase>().Blob;
            var rule = new HireRule();
            var answer = rule.Check(new FixedString64Bytes(name), new ContentId(classKey), look.HasValue, look ?? default, ref content.Value, sim.GetSingleton<EconomyRules>(), hiredBefore, sim.GetSingleton<PlayerWallet>(), out int classIndex);
            Assert.That(answer, Is.EqualTo(expected), $"{name} {classKey}: the rule");
            Assert.That(classIndex, Is.EqualTo(answer == HireCheck.NoName ? -1 : content.Value.FindClass(new ContentId(classKey))), "the class found, -1 before the class check");

            if (look.HasValue)
            {
                sim.Hire(name, classKey, look.Value);
            }
            else
            {
                sim.Hire(name, classKey);
            }

            bool isHired = sim.CountEntitiesWith<Character>() > hiredBefore;
            Assert.That(isHired, Is.EqualTo(answer == HireCheck.Allowed), $"{name} {classKey}: the system took what the rule allows");
            if (!isHired)
            {
                Assert.That(sim.GetSingleton<CommandRejectedEvent>().Reason.ToString(), Is.EqualTo(rule.ReasonOf(answer).ToString()), "the rule's words");
            }
        }

        /// <summary>The authoring economy's shape: one free hire, then HireCost.</summary>
        private EconomyRules Rules()
        {
            var rules = new TestConfig().CreateEconomyRules();
            rules.HireCost = HireCost;
            rules.FreeHires = 1;
            return rules;
        }
    }
}
