using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Quests;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Quests
{
    /// <summary>The one rule of taking a quest, asked by TakeQuestSystem and the quests window's read.</summary>
    public sealed class QuestTakeRuleTests
    {
        [Test]
        public void Answers_Unknown_Taken_CompletedOneTime_NeedsQuest_LogFull_InTakeQuestSystemsOrder()
        {
            using var sim = new SimTestWorld(ticks: 1);
            var config = sim.GetSingleton<SimConfig>();
            config.MaxActiveQuests = 1;

            Assert.That(Check(sim, config, "rat_hunt"), Is.EqualTo(QuestTake.Allowed));
            Assert.That(Check(sim, config, "missing_quest"), Is.EqualTo(QuestTake.Unknown));
            Assert.That(Check(sim, config, "king_slayer"), Is.EqualTo(QuestTake.NeedsQuest));

            // One quest taken fills a log of one: Taken comes before LogFull, NeedsQuest before LogFull.
            Active(sim).Add(new ActiveQuest { QuestId = new ContentId("veteran") });
            Assert.That(Check(sim, config, "veteran"), Is.EqualTo(QuestTake.Taken));
            Assert.That(Check(sim, config, "king_slayer"), Is.EqualTo(QuestTake.NeedsQuest));
            Assert.That(Check(sim, config, "rat_hunt"), Is.EqualTo(QuestTake.LogFull));

            // Taken comes before Completed; a completed one-time quest is Completed, a repeatable one takeable again.
            Completed(sim).Add(new CompletedQuest { QuestId = new ContentId("veteran") });
            Completed(sim).Add(new CompletedQuest { QuestId = new ContentId("rat_hunt") });
            Assert.That(Check(sim, config, "veteran"), Is.EqualTo(QuestTake.Taken));
            Active(sim).Clear();
            Assert.That(Check(sim, config, "veteran"), Is.EqualTo(QuestTake.Completed), "one-time");
            Assert.That(Check(sim, config, "rat_hunt"), Is.EqualTo(QuestTake.Allowed), "a repeatable quest again");
            Assert.That(Check(sim, config, "king_slayer"), Is.EqualTo(QuestTake.Allowed), "its chain unlocked");

            Active(sim).Add(new ActiveQuest { QuestId = new ContentId("tail_collector") });
            Assert.That(Check(sim, config, "veteran"), Is.EqualTo(QuestTake.Completed), "Completed before LogFull");
            Assert.That(Check(sim, config, "missing_quest"), Is.EqualTo(QuestTake.Unknown), "Unknown first");
        }

        /// <summary>The place is no business of the rule: the quests window lists what an NPC gives from anywhere (QuestGivers asks the place).</summary>
        [Test]
        public void QuestOfAnNpc_AllowedWithoutAskingThePlace()
        {
            using var sim = new SimTestWorld(new NpcContent().Create(), ticks: 1);

            Assert.That(Check(sim, sim.GetSingleton<SimConfig>(), NpcContent.Quest), Is.EqualTo(QuestTake.Allowed));
        }

        [Test]
        public void TakeQuestSystem_AsksTheRule_RejectsWithQuestRefusalsWords()
        {
            using var sim = new SimTestWorld(ticks: 1);
            var config = sim.GetSingleton<SimConfig>();
            config.MaxActiveQuests = 1;
            sim.SetSingleton(config);

            AssertRefused(sim, "missing_quest", QuestRefusals.Unknown);
            AssertRefused(sim, "king_slayer", QuestRefusals.NeedsQuest);
            sim.TakeQuest("veteran");
            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(0));
            AssertRefused(sim, "veteran", QuestRefusals.Taken);
            AssertRefused(sim, "rat_hunt", QuestRefusals.LogFull);
            Completed(sim).Add(new CompletedQuest { QuestId = new ContentId("veteran") });
            sim.AbandonQuest("veteran");
            AssertRefused(sim, "veteran", QuestRefusals.Completed);

            Assert.That((QuestRefusals.Unknown, QuestRefusals.Taken, QuestRefusals.Completed, QuestRefusals.NeedsQuest, QuestRefusals.LogFull), Is.EqualTo((
                "Unknown quest.", "The quest is already taken.", "The quest is already completed.", "The quest needs another quest completed first.", "The quest log is full.")));
        }

        private QuestTake Check(SimTestWorld sim, SimConfig config, string questKey)
        {
            var log = sim.QuestLogEntity;
            var rule = new QuestTakeRule(sim.EntityManager.GetBuffer<ActiveQuest>(log, true), sim.EntityManager.GetBuffer<CompletedQuest>(log, true), config);
            var content = sim.GetSingleton<ContentDatabase>().Blob;
            return rule.Check(new ContentId(questKey), ref content.Value);
        }

        private DynamicBuffer<ActiveQuest> Active(SimTestWorld sim)
        {
            return sim.EntityManager.GetBuffer<ActiveQuest>(sim.QuestLogEntity);
        }

        private DynamicBuffer<CompletedQuest> Completed(SimTestWorld sim)
        {
            return sim.EntityManager.GetBuffer<CompletedQuest>(sim.QuestLogEntity);
        }

        private void AssertRefused(SimTestWorld sim, string questKey, string reason)
        {
            sim.TakeQuest(questKey);
            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1), questKey);
            Assert.That(sim.GetSingleton<CommandRejectedEvent>().Reason.ToString(), Is.EqualTo(reason), questKey);
        }
    }
}
