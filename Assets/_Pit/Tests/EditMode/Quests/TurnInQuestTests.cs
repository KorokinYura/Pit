using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Quests;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Quests
{
    /// <summary>Claiming a quest; its rules are in QuestProgressTests, this is what a refusal leaves.</summary>
    public sealed class TurnInQuestTests
    {
        /// <summary>A refused claim moves no change version, so the stash's and the quest log's readers skip the tick.</summary>
        [Test]
        public void RefusedTurnIn_StashAndLogVersionsUnchanged()
        {
            using var sim = new SimTestWorld(ticks: 1);
            sim.DisableDecisions();
            sim.TakeQuest("tail_collector");
            sim.Give(sim.Stash, "rat_tail", 3);
            sim.Tick();
            var log = sim.QuestLogEntity;
            uint stash = sim.ChangeVersionOf<InventorySlot>(sim.Stash);
            uint active = sim.ChangeVersionOf<ActiveQuest>(log);
            uint completed = sim.ChangeVersionOf<CompletedQuest>(log);

            sim.TurnInQuest("tail_collector");
            Assert.That(sim.GetSingleton<CommandRejectedEvent>().Reason.ToString(), Is.EqualTo(QuestRefusals.NotFinished), "no rat killed");
            sim.TurnInQuest("veteran");
            Assert.That(sim.GetSingleton<CommandRejectedEvent>().Reason.ToString(), Is.EqualTo(QuestRefusals.NotTaken));
            sim.TurnInQuest("missing_quest");
            Assert.That(sim.GetSingleton<CommandRejectedEvent>().Reason.ToString(), Is.EqualTo(QuestRefusals.NotTaken));

            Assert.That(sim.ChangeVersionOf<InventorySlot>(sim.Stash), Is.EqualTo(stash), "the stash");
            Assert.That(sim.ChangeVersionOf<ActiveQuest>(log), Is.EqualTo(active), "the taken quests");
            Assert.That(sim.ChangeVersionOf<CompletedQuest>(log), Is.EqualTo(completed), "the completed quests");
            Assert.That(sim.ActiveQuests.Length, Is.EqualTo(1));
        }

        /// <summary>Only a quest's first completion is recorded, so a repeatable quest's next claim leaves the completed list unwritten.</summary>
        [Test]
        public void RepeatableSecondClaim_CompletedQuestNotWritten()
        {
            using var sim = new SimTestWorld(ticks: 1);
            sim.DisableDecisions();
            var hero = sim.Hire("hero", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), "field");
            ClaimRatHunt(sim, hero);
            var log = sim.QuestLogEntity;
            uint completed = sim.ChangeVersionOf<CompletedQuest>(log);

            ClaimRatHunt(sim, hero);

            Assert.That(sim.ChangeVersionOf<CompletedQuest>(log), Is.EqualTo(completed));
            Assert.That(sim.CompletedQuests, Is.EqualTo(new[] { new ContentId("rat_hunt") }));
        }

        /// <summary>The reward doesn't fit: the quest stays finished and is claimed once there is room.</summary>
        [Test]
        public void Claim_RewardDoesNotFitStash_RefusedStaysFinished()
        {
            using var sim = TailQuest(1, 4, "rage_potion");
            var before = new Belongings(sim);

            sim.TurnInQuest("tail_collector");
            before.AssertRefused("The stash is full.");

            sim.Put(sim.InventoryOf(sim.Stash), 0, "rat_tail", 3);
            sim.TurnInQuest("tail_collector");
            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(sim.ActiveQuests, Is.Empty);
        }

        /// <summary>In a full stash and in one over its capacity.</summary>
        [Test]
        public void Claim_BroughtItemsFreeTheSlot_RewardTakesIt([Values(false, true)] bool isOverCapacity)
        {
            using var sim = TailQuest(1, 3, "rage_potion");
            if (isOverCapacity)
            {
                sim.Put(sim.InventoryOf(sim.Stash), 1, "leather_cap", 1);
            }

            sim.TurnInQuest("tail_collector");

            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(sim.SeenItem(sim.InventoryOf(sim.Stash), 0), Is.EqualTo(new ContentId("rage_potion")));
        }

        /// <summary>The first of two rewards fits, the second doesn't: none is given.</summary>
        [Test]
        public void Claim_OneOfTwoRewardsFits_Refused()
        {
            using var sim = TailQuest(2, 4, "rage_potion", "leather_cap");
            var before = new Belongings(sim);

            sim.TurnInQuest("tail_collector");

            before.AssertRefused("The stash is full.");
        }

        /// <summary>Two finished quests and room for one reward: whichever the simulation's order takes first gets it, the other stays finished.</summary>
        [Test]
        public void TwoClaimsSameTick_RoomForOneReward_SecondRefused()
        {
            var content = new TestContent().Create();
            BringTails(content, "tail_collector", "rage_potion");
            BringTails(content, "veteran", "leather_cap");
            using var sim = new SimTestWorld(content, ticks: 1, stashCapacity: 2);
            sim.TakeQuest("tail_collector");
            sim.TakeQuest("veteran");
            sim.Put(sim.InventoryOf(sim.Stash), 0, "rat_tail", 10);
            sim.Tick();

            sim.Queue(new TurnInQuestRequest { QuestId = new ContentId("tail_collector") });
            sim.Queue(new TurnInQuestRequest { QuestId = new ContentId("veteran") });
            sim.Tick();

            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { "The stash is full." }));
            Assert.That(sim.ActiveQuests.Length, Is.EqualTo(1), "one claimed, one kept");
            bool isCollectorKept = sim.ActiveQuests[0].QuestId == new ContentId("tail_collector");
            var stash = sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash, true).AsNativeArray().ToArray();
            Assert.That(stash.Select(slot => (slot.ItemId, slot.Count)), Is.EqualTo(new[] { (new ContentId("rat_tail"), 7), (new ContentId(isCollectorKept ? "leather_cap" : "rage_potion"), 1) }), "one quest's tails taken, one reward given");

            sim.Put(sim.InventoryOf(sim.Stash), 0, "rat_tail", 3);
            sim.TurnInQuest(isCollectorKept ? "tail_collector" : "veteran");
            Assert.That(sim.RejectionReasons(), Is.Empty, "still finished: claimed once there is room");
        }

        /// <summary>Makes a quest ask only for 3 tails and give one item.</summary>
        private void BringTails(ContentDefinitions content, string questKey, string reward)
        {
            var quest = content.Quests.Find(definition => definition.Key == questKey);
            quest.Objectives = new List<QuestObjectiveDefinition> { new QuestObjectiveDefinition { Kind = QuestObjectiveKind.BringItems, Item = "rat_tail", Count = 3 } };
            quest.RewardItems = new List<QuestRewardDefinition> { new QuestRewardDefinition { Item = reward, Count = 1 } };
        }

        /// <summary>The tail_collector quest asking only for its 3 tails and giving these items, taken, with this many tails in a stash of this capacity.</summary>
        private SimTestWorld TailQuest(int capacity, int tails, params string[] rewards)
        {
            var content = new TestContent().Create();
            var quest = content.Quests.Find(definition => definition.Key == "tail_collector");
            quest.Objectives.RemoveAll(objective => objective.Kind == QuestObjectiveKind.Kill);
            quest.RewardItems = rewards.Select(item => new QuestRewardDefinition { Item = item, Count = 1 }).ToList();
            var sim = new SimTestWorld(content, ticks: 1, stashCapacity: capacity);
            try
            {
                sim.TakeQuest("tail_collector");
                sim.Put(sim.InventoryOf(sim.Stash), 0, "rat_tail", tails);
                sim.Tick();
            }
            catch
            {
                sim.Dispose();
                throw;
            }

            return sim;
        }

        private void ClaimRatHunt(SimTestWorld sim, Entity hero)
        {
            sim.TakeQuest("rat_hunt");
            for (int i = 0; i < 3; i++)
            {
                var enemy = sim.SpawnEnemy("rat", "field", new float2(3.5f + i, 5.5f));
                sim.EntityManager.AddComponentData(sim.EntityManager.CreateEntity(), new DamageRequest { Target = enemy, Source = hero, Amount = PointReads.Hundredths(10000) });
            }

            sim.Tick();
            sim.TurnInQuest("rat_hunt");
            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(0), "claimed");
        }
    }
}
