using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Quests;
using Pit.Tests.Support;

namespace Pit.Tests.Quests
{
    /// <summary>The Craft objective: the runs of recipes that take an item, from the take on.</summary>
    public sealed class CraftObjectiveTests
    {
        private const string Quest = "smith";

        [Test]
        public void RecipeThatTakesTheItem_CountsItsRuns()
        {
            using var sim = Begun(3);
            sim.TakeQuest(Quest);

            sim.Craft("treated_leather", 2);
            Assert.That(sim.RejectionReasons(), Is.Empty, "precondition");
            Assert.That(Progress(sim), Is.EqualTo(2));

            sim.Craft("treated_leather", 2);
            Assert.That(Progress(sim), Is.EqualTo(3), "at most what it asks");
        }

        [Test]
        public void AnotherRecipe_OrARefusedCraft_CountsNothing()
        {
            using var sim = Begun(1);
            sim.TakeQuest(Quest);

            sim.Craft("long_sword");
            Assert.That(sim.RejectionReasons(), Is.Empty, "precondition");
            Assert.That(sim.CountOf(sim.Stash, "long_sword"), Is.EqualTo(1), "precondition");
            Assert.That(Progress(sim), Is.Zero);

            sim.Craft("treated_leather", 1000);
            Assert.That(sim.RejectionReasons(), Has.Length.EqualTo(1), "precondition");
            Assert.That(Progress(sim), Is.Zero);
        }

        [Test]
        public void CraftedBeforeTheTake_DoesNotCount()
        {
            using var sim = Begun(1);
            sim.Craft("treated_leather");
            Assert.That(sim.RejectionReasons(), Is.Empty, "precondition");

            sim.TakeQuest(Quest);
            sim.Tick(2);

            Assert.That(Progress(sim), Is.Zero);
        }

        /// <summary>What was made may be sold or worn: the claim asks for the craft, not for the thing.</summary>
        [Test]
        public void Claim_NeedsTheCraft_NotItsResult()
        {
            using var sim = Begun(1);
            sim.TakeQuest(Quest);
            sim.TurnInQuest(Quest);
            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { QuestRefusals.NotFinished }));

            sim.Craft("treated_leather");
            sim.Sell(Enumerable.Range(0, 100).First(slot => sim.SeenItem(sim.InventoryOf(sim.Stash), slot) == new ContentId("treated_leather")), "treated_leather");
            Assert.That(sim.CountOf(sim.Stash, "treated_leather"), Is.Zero, "precondition");
            sim.TurnInQuest(Quest);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(sim.CompletedQuests, Has.Member(new ContentId(Quest)));
        }

        /// <summary>A quest of the board that asks for this many crafts with leather, and a stash for any recipe.</summary>
        private SimTestWorld Begun(int count)
        {
            var content = new TestContent().Create();
            var quest = new QuestDefinition { Key = Quest };
            quest.Objectives.Add(new QuestObjectiveDefinition { Kind = QuestObjectiveKind.Craft, Item = "leather", Count = count });
            content.Quests.Add(quest);
            var sim = new SimTestWorld(content, decisions: false, ticks: 1);
            foreach (var (item, amount) in new[] { ("leather", 30), ("long_sword_blade", 1), ("iron_ore", 3), ("coal", 2), ("crystal", 10) })
            {
                sim.Give(sim.Stash, item, amount);
            }

            return sim;
        }

        private int Progress(SimTestWorld sim)
        {
            return sim.ActiveQuests.Single(quest => quest.QuestId == new ContentId(Quest)).Progress.x;
        }
    }
}
