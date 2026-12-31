using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Economy;
using Pit.Sim.Items;
using Pit.Sim.Quests;
using Pit.Sim.Roster;
using Pit.Tests.Support;

namespace Pit.Tests.Roster
{
    /// <summary>The free hires a quest gives: into the wallet, used after the config's own, one a hire.</summary>
    public sealed class FreeHireTests
    {
        private const int HireCost = 1000;
        private const string Quest = "veteran";

        [Test]
        public void WalletsFreeHire_UsedAfterTheConfigs_Once()
        {
            using var sim = NewSim();
            (sim.FreeHires, sim.Gold) = (1, HireCost);

            sim.Hire("a", "warrior");
            Assert.That((sim.FreeHires, sim.Gold), Is.EqualTo((1, (long)HireCost)), "the config's first");
            sim.Hire("b", "cleric");
            Assert.That((sim.FreeHires, sim.Gold), Is.EqualTo((0, (long)HireCost)), "then the wallet's, for any class");
            sim.Hire("c", "warrior");
            Assert.That((sim.FreeHires, sim.Gold), Is.EqualTo((0, 0L)), "then gold");
            Assert.That(sim.CountEntitiesWith<Character>(), Is.EqualTo(3));
        }

        [Test]
        public void TwoHiresInOneTick_OneFree_TheSecondPays([Values] bool hasGold)
        {
            using var sim = NewSim();
            sim.Hire("a", "warrior");
            (sim.FreeHires, sim.Gold) = (1, hasGold ? HireCost : HireCost - 1);

            sim.Queue(new HireCharacterRequest { Name = "b", ClassId = new ContentId("warrior") });
            sim.Hire("c", "warrior");

            Assert.That((sim.FreeHires, sim.Gold), Is.EqualTo((0, hasGold ? 0L : HireCost - 1)));
            Assert.That(sim.CountEntitiesWith<Character>(), Is.EqualTo(hasGold ? 3 : 2));
            Assert.That(sim.RejectionReasons(), Is.EqualTo(hasGold ? new string[0] : new[] { RosterRefusals.NoGold }));
        }

        [Test]
        public void RefusedHire_KeepsTheFreeHire()
        {
            using var sim = NewSim();
            sim.Hire("a", "warrior");
            sim.FreeHires = 1;
            var before = new Belongings(sim);

            sim.Hire(" ", "warrior");

            before.AssertRefused(RosterRefusals.NoName);
        }

        /// <summary>The first character uses the config's, so what a quest gave is there for the next; without any of the config's it uses that.</summary>
        [Test]
        public void NewGame_UsesTheConfigsFirst([Values(0, 1)] int configs)
        {
            using var sim = NewSim(configs);
            sim.FreeHires = 1;

            sim.StartGame("Bran", "warrior");

            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That((sim.FreeHires, sim.Gold), Is.EqualTo((configs, 0L)));
        }

        /// <summary>The claim adds them to the wallet; how many may be in groups at once is a reward of its own.</summary>
        [Test]
        public void Claim_AddsFreeHires_NotPlaces()
        {
            var content = new TestContent().Create();
            content.Quests.Find(quest => quest.Key == Quest).RewardFreeHires = 2;
            using var sim = NewSim(content: content);
            var hero = sim.Hire("a", "warrior");
            sim.FreeHires = 1;
            int limit = sim.ActiveCharacterLimit;
            sim.TakeQuest(Quest);
            sim.TurnInQuest(Quest);
            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { QuestRefusals.NotFinished }), "precondition");
            Assert.That(sim.FreeHires, Is.EqualTo(1));

            sim.SetLevel(hero, 3);
            sim.TurnInQuest(Quest);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That((sim.FreeHires, sim.ActiveCharacterLimit), Is.EqualTo((3, limit)));
        }

        private SimTestWorld NewSim(int configsFreeHires = 1, ContentDefinitions? content = null)
        {
            var sim = new SimTestWorld(content, decisions: false, ticks: 1, startLocation: "arena");
            var economy = sim.GetSingleton<EconomyRules>();
            (economy.HireCost, economy.FreeHires) = (HireCost, configsFreeHires);
            sim.SetSingleton(economy);
            return sim;
        }
    }
}
