using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Quests;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Mathematics;

namespace Pit.Tests.Quests
{
    public sealed class QuestLogTests
    {
        [Test]
        public void Take_AddsActiveWithZeroProgress()
        {
            using var sim = Started();

            sim.TakeQuest("tail_collector");

            Assert.That(Rejections(sim), Is.EqualTo(0));
            var quest = sim.ActiveQuests.Single();
            Assert.That(quest.QuestId, Is.EqualTo(new ContentId("tail_collector")));
            Assert.That(quest.Progress, Is.EqualTo(int4.zero));
        }

        [Test]
        public void Take_FromLocation_Allowed()
        {
            using var sim = Started();
            sim.SendGroup(sim.CreateGroup(sim.Hire("a", "warrior")), "field");

            sim.TakeQuest("rat_hunt");

            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(sim.ActiveQuests.Length, Is.EqualTo(1));
        }

        [Test]
        public void Take_AlreadyActive_Rejected()
        {
            using var sim = Started();
            sim.TakeQuest("rat_hunt");

            sim.TakeQuest("rat_hunt");

            Assert.That(RejectionReason(sim), Is.EqualTo("The quest is already taken."));
            Assert.That(sim.ActiveQuests.Length, Is.EqualTo(1));
        }

        [Test]
        public void Take_Unknown_Rejected()
        {
            using var sim = Started();

            sim.TakeQuest("missing_quest");

            Assert.That(RejectionReason(sim), Is.EqualTo("Unknown quest."));
            Assert.That(sim.ActiveQuests, Is.Empty);
        }

        [Test]
        public void Take_ChainNotUnlocked_Rejected()
        {
            using var sim = Started();

            sim.TakeQuest("king_slayer");

            Assert.That(RejectionReason(sim), Is.EqualTo("The quest needs another quest completed first."));
            Assert.That(sim.ActiveQuests, Is.Empty);
        }

        [Test]
        public void Take_ChainUnlocked_Allowed()
        {
            using var sim = Started();
            Complete(sim, "rat_hunt");

            sim.TakeQuest("king_slayer");

            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(sim.ActiveQuests.Single().QuestId, Is.EqualTo(new ContentId("king_slayer")));
        }

        [Test]
        public void Take_CompletedOneTime_Rejected()
        {
            using var sim = Started();
            Complete(sim, "rat_hunt");
            Complete(sim, "king_slayer");

            sim.TakeQuest("king_slayer");
            Assert.That(RejectionReason(sim), Is.EqualTo("The quest is already completed."));

            sim.TakeQuest("rat_hunt");
            Assert.That(Rejections(sim), Is.EqualTo(0), "repeatable");
            Assert.That(sim.ActiveQuests.Single().QuestId, Is.EqualTo(new ContentId("rat_hunt")));
        }

        /// <summary>The highest character counts, wherever it is: in the pool while the others are out, and dead.</summary>
        [Test]
        public void Take_RequiredLevel_OfTheHighestCharacter([Values] Highest highest)
        {
            var content = new TestContent().Create();
            Quest(content, "veteran").RequiredLevel = 3;
            using var sim = new SimTestWorld(content, decisions: false, ticks: 1);
            sim.TakeQuest("veteran");
            Assert.That(RejectionReason(sim), Is.EqualTo("The quest needs a higher level."), "nobody hired");

            var veteran = sim.Hire("veteran", "warrior");
            var other = sim.Hire("other", "warrior");
            sim.SendGroup(sim.CreateGroup(highest == Highest.InThePool ? other : veteran), "field");
            sim.SetLevel(veteran, 2);
            sim.TakeQuest("veteran");
            Assert.That(RejectionReason(sim), Is.EqualTo("The quest needs a higher level."), "one level below");
            Assert.That(sim.ActiveQuests, Is.Empty);

            sim.SetLevel(veteran, 3);
            if (highest == Highest.Dead)
            {
                sim.RequestDamage(veteran, 100_000);
                sim.Tick();
                Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(veteran), Is.True, "precondition: dead");
            }

            sim.TakeQuest("veteran");
            Assert.That(Rejections(sim), Is.Zero);
            Assert.That(sim.ActiveQuests.Single().QuestId, Is.EqualTo(new ContentId("veteran")));
        }

        [Test]
        public void Take_OverLimit_Rejected()
        {
            using var sim = Started();
            var config = sim.GetSingleton<SimConfig>();
            config.MaxActiveQuests = 1;
            sim.SetSingleton(config);
            sim.TakeQuest("rat_hunt");

            sim.TakeQuest("veteran");

            Assert.That(RejectionReason(sim), Is.EqualTo("The quest log is full."));
            Assert.That(sim.ActiveQuests.Single().QuestId, Is.EqualTo(new ContentId("rat_hunt")));
        }

        [Test]
        public void Take_SeveralInOneTick_QuestIdOrder()
        {
            using var sim = Started();
            var config = sim.GetSingleton<SimConfig>();
            config.MaxActiveQuests = 1;
            sim.SetSingleton(config);
            var keys = new[] { "veteran", "rat_hunt", "tail_collector" };

            foreach (var key in keys)
            {
                sim.EntityManager.AddComponentData(sim.EntityManager.CreateEntity(), new TakeQuestRequest { QuestId = new ContentId(key) });
            }

            sim.Tick();

            var first = keys.Select(key => new ContentId(key)).OrderBy(id => id.Value).First();
            Assert.That(sim.ActiveQuests.Single().QuestId, Is.EqualTo(first));
            Assert.That(Rejections(sim), Is.EqualTo(2));
        }

        [Test]
        public void Abandon_RemovesQuest()
        {
            using var sim = Started();
            sim.TakeQuest("rat_hunt");
            sim.TakeQuest("veteran");

            sim.AbandonQuest("rat_hunt");

            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(sim.ActiveQuests.Single().QuestId, Is.EqualTo(new ContentId("veteran")));
            Assert.That(sim.CompletedQuests, Is.Empty);
        }

        [Test]
        public void Take_SameQuestTwiceInOneTick_OneTaken()
        {
            using var sim = Started();
            for (int i = 0; i < 2; i++)
            {
                sim.EntityManager.AddComponentData(sim.EntityManager.CreateEntity(), new TakeQuestRequest { QuestId = new ContentId("rat_hunt") });
            }

            sim.Tick();

            Assert.That(RejectionReason(sim), Is.EqualTo("The quest is already taken."));
            Assert.That(sim.ActiveQuests.Length, Is.EqualTo(1));
        }

        [Test]
        public void TakeAndAbandon_InOneTick_TakeFirst()
        {
            using var sim = Started();
            sim.EntityManager.AddComponentData(sim.EntityManager.CreateEntity(), new AbandonQuestRequest { QuestId = new ContentId("rat_hunt") });
            sim.EntityManager.AddComponentData(sim.EntityManager.CreateEntity(), new TakeQuestRequest { QuestId = new ContentId("rat_hunt") });

            sim.Tick();

            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(sim.ActiveQuests, Is.Empty);
        }

        [Test]
        public void Abandon_ThenTakeAgain_StartsFromZero()
        {
            using var sim = Started();
            sim.TakeQuest("rat_hunt");
            var log = sim.EntityManager.GetBuffer<ActiveQuest>(sim.QuestLogEntity);
            log[0] = new ActiveQuest { QuestId = log[0].QuestId, Progress = new int4(2, 0, 0, 0) };

            sim.AbandonQuest("rat_hunt");
            sim.TakeQuest("rat_hunt");

            Assert.That(sim.ActiveQuests.Single().Progress, Is.EqualTo(int4.zero));
        }

        [Test]
        public void Abandon_NotActive_Rejected()
        {
            using var sim = Started();

            sim.AbandonQuest("rat_hunt");

            Assert.That(RejectionReason(sim), Is.EqualTo("The quest is not taken."));
        }

        [Test]
        public void Build_QuestObjectives()
        {
            using var blob = new ContentBlobBuilder().Build(new TestContent().Create());
            ref var collector = ref blob.Value.Quests[blob.Value.FindQuest(new ContentId("tail_collector"))];
            ref var veteran = ref blob.Value.Quests[blob.Value.FindQuest(new ContentId("veteran"))];
            ref var hunt = ref blob.Value.Quests[blob.Value.FindQuest(new ContentId("rat_hunt"))];
            ref var king = ref blob.Value.Quests[blob.Value.FindQuest(new ContentId("king_slayer"))];

            Assert.That(collector.Objectives.Length, Is.EqualTo(2));
            Assert.That(collector.Objectives[0].Kind, Is.EqualTo(QuestObjectiveKind.Kill));
            Assert.That(collector.Objectives[0].EnemyId, Is.EqualTo(new ContentId("rat")));
            Assert.That(collector.Objectives[0].LocationId.IsNone, Is.True);
            Assert.That(collector.Objectives[1].Kind, Is.EqualTo(QuestObjectiveKind.BringItems));
            Assert.That(collector.Objectives[1].ItemId, Is.EqualTo(new ContentId("rat_tail")));
            Assert.That(collector.Objectives[1].Count, Is.EqualTo(3));
            Assert.That(veteran.Objectives[0].Kind, Is.EqualTo(QuestObjectiveKind.ReachLevel));
            Assert.That(veteran.Objectives[0].Count, Is.EqualTo(3));
            Assert.That(hunt.Objectives[0].LocationId, Is.EqualTo(new ContentId("field")));
            Assert.That(hunt.IsRepeatable, Is.True);
            Assert.That(hunt.RewardItems[0].ItemId, Is.EqualTo(new ContentId("rage_potion")));
            Assert.That(king.RequiredQuestId, Is.EqualTo(new ContentId("rat_hunt")));
            Assert.That(king.RewardActiveCharacterSlots, Is.EqualTo(1));
            Assert.That(king.RewardGold, Is.EqualTo(100));
        }

        [Test]
        public void Build_QuestUnknownReference_Throws()
        {
            var enemy = new TestContent().Create();
            Quest(enemy, "rat_hunt").Objectives[0].Enemy = "missing_enemy";
            var location = new TestContent().Create();
            Quest(location, "rat_hunt").Objectives[0].Location = "missing_location";
            var reward = new TestContent().Create();
            Quest(reward, "rat_hunt").RewardItems[0].Item = "missing_item";
            var required = new TestContent().Create();
            Quest(required, "king_slayer").Requires = "missing_quest";
            var giver = new TestContent().Create();
            Quest(giver, "rat_hunt").Giver = "stands_nowhere";

            foreach (var (definitions, key) in new[] { (enemy, "missing_enemy"), (location, "missing_location"), (reward, "missing_item"), (required, "missing_quest"), (giver, "stands_nowhere") })
            {
                Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<KeyNotFoundException>().With.Message.Contains(key));
            }
        }

        [Test]
        public void Build_BadObjectives_Throws()
        {
            var none = new TestContent().Create();
            Quest(none, "veteran").Objectives.Clear();
            var five = new TestContent().Create();
            for (int i = 0; i < 4; i++)
            {
                Quest(five, "veteran").Objectives.Add(new QuestObjectiveDefinition { Kind = QuestObjectiveKind.ReachLevel, Count = 3 });
            }

            var killWithItem = new TestContent().Create();
            Quest(killWithItem, "rat_hunt").Objectives[0].Item = "rat_tail";
            var killWithoutEnemy = new TestContent().Create();
            Quest(killWithoutEnemy, "rat_hunt").Objectives[0].Enemy = null;
            var bringWithEnemy = new TestContent().Create();
            Quest(bringWithEnemy, "tail_collector").Objectives[1].Enemy = "rat";
            var bringWithLocation = new TestContent().Create();
            Quest(bringWithLocation, "tail_collector").Objectives[1].Location = "field";
            var bringWithoutItem = new TestContent().Create();
            Quest(bringWithoutItem, "tail_collector").Objectives[1].Item = null;
            var levelWithEnemy = new TestContent().Create();
            Quest(levelWithEnemy, "veteran").Objectives[0].Enemy = "rat";
            var levelWithLocation = new TestContent().Create();
            Quest(levelWithLocation, "veteran").Objectives[0].Location = "field";
            var negativeSlots = new TestContent().Create();
            Quest(negativeSlots, "king_slayer").RewardActiveCharacterSlots = -1;
            var levelOne = new TestContent().Create();
            Quest(levelOne, "veteran").Objectives[0].Count = 1;
            var levelWithItem = new TestContent().Create();
            Quest(levelWithItem, "veteran").Objectives[0].Item = "rat_tail";
            var zeroKills = new TestContent().Create();
            Quest(zeroKills, "rat_hunt").Objectives[0].Count = 0;
            var zeroReward = new TestContent().Create();
            Quest(zeroReward, "rat_hunt").RewardItems[0].Count = 0;
            var negativeGold = new TestContent().Create();
            Quest(negativeGold, "rat_hunt").RewardGold = -1;
            var bringTwice = new TestContent().Create();
            Quest(bringTwice, "tail_collector").Objectives.Add(new QuestObjectiveDefinition { Kind = QuestObjectiveKind.BringItems, Item = "rat_tail", Count = 2 });

            var cases = new[]
            {
                (none, "veteran"), (five, "veteran"), (killWithItem, "rat_hunt"), (killWithoutEnemy, "rat_hunt"),
                (bringWithEnemy, "tail_collector"), (bringWithLocation, "tail_collector"), (levelOne, "veteran"),
                (levelWithItem, "veteran"), (zeroKills, "rat_hunt"), (zeroReward, "rat_hunt"), (negativeGold, "rat_hunt"),
                (bringWithoutItem, "tail_collector"), (levelWithEnemy, "veteran"), (levelWithLocation, "veteran"), (negativeSlots, "king_slayer"),
                (bringTwice, "tail_collector"),
            };
            foreach (var (definitions, key) in cases)
            {
                Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains(key), key);
            }
        }

        [Test]
        public void Build_QuestChainLoop_Throws()
        {
            var loop = new TestContent().Create();
            Quest(loop, "rat_hunt").Requires = "king_slayer";
            var self = new TestContent().Create();
            Quest(self, "veteran").Requires = "veteran";

            Assert.That(() => new ContentBlobBuilder().Build(loop), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("rat_hunt"));
            Assert.That(() => new ContentBlobBuilder().Build(self), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("veteran"));
        }

        [Test]
        public void Build_RepeatableQuestWithCharacterSlots_Throws()
        {
            var definitions = new TestContent().Create();
            Quest(definitions, "rat_hunt").RewardActiveCharacterSlots = 1;

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("rat_hunt"));
        }

        /// <summary>A refused take or abandon moves no change version, so the quest log's and the stash's readers skip the tick.</summary>
        [Test]
        public void RefusedTakeAndAbandon_LogAndStashVersionsUnchanged()
        {
            using var sim = Started();
            sim.TakeQuest("rat_hunt");
            sim.Give(sim.Stash, "rat_tail", 1);
            sim.Tick();
            var log = sim.QuestLogEntity;
            uint active = sim.ChangeVersionOf<ActiveQuest>(log);
            uint completed = sim.ChangeVersionOf<CompletedQuest>(log);
            uint stash = sim.ChangeVersionOf<Pit.Sim.Items.InventorySlot>(sim.Stash);

            sim.TakeQuest("rat_hunt");
            Assert.That(RejectionReason(sim), Is.EqualTo(QuestRefusals.Taken));
            sim.TakeQuest("king_slayer");
            Assert.That(RejectionReason(sim), Is.EqualTo(QuestRefusals.NeedsQuest));
            Assert.That(sim.ChangeVersionOf<ActiveQuest>(log), Is.EqualTo(active), "the taken quests, after the takes");
            sim.AbandonQuest("veteran");
            Assert.That(RejectionReason(sim), Is.EqualTo(QuestRefusals.NotTaken));

            Assert.That(sim.ChangeVersionOf<ActiveQuest>(log), Is.EqualTo(active), "the taken quests, after the abandon");
            Assert.That(sim.ChangeVersionOf<CompletedQuest>(log), Is.EqualTo(completed), "the completed quests");
            Assert.That(sim.ChangeVersionOf<Pit.Sim.Items.InventorySlot>(sim.Stash), Is.EqualTo(stash), "the stash");
        }

        /// <summary>An abandon sent while the config is streamed out waits for it, as a take does, and is not lost.</summary>
        [Test]
        public void Abandon_ConfigStreamedOut_AppliedWhenItIsBack()
        {
            using var sim = Started();
            sim.TakeQuest("rat_hunt");
            var config = sim.GetSingleton<SimConfig>();
            using var query = sim.EntityManager.CreateEntityQuery(Unity.Entities.ComponentType.ReadOnly<SimConfig>());
            sim.EntityManager.DestroyEntity(query.GetSingletonEntity());

            sim.AbandonQuest("rat_hunt");
            Assert.That(sim.ActiveQuests.Length, Is.EqualTo(1), "waits while the config is out");

            sim.EntityManager.AddComponentData(sim.EntityManager.CreateEntity(), config);
            sim.Tick();

            Assert.That(Rejections(sim), Is.Zero);
            Assert.That(sim.ActiveQuests, Is.Empty);
        }

        public enum Highest
        {
            InThePool,
            Out,
            Dead,
        }

        private SimTestWorld Started()
        {
            return new SimTestWorld(ticks: 1);
        }

        /// <summary>Records a quest as completed, as claiming it does.</summary>
        private void Complete(SimTestWorld sim, string questKey)
        {
            sim.EntityManager.GetBuffer<CompletedQuest>(sim.QuestLogEntity).Add(new CompletedQuest { QuestId = new ContentId(questKey) });
        }

        private QuestDefinition Quest(ContentDefinitions definitions, string key)
        {
            return definitions.Quests.Find(quest => quest.Key == key);
        }

        private int Rejections(SimTestWorld sim)
        {
            return sim.CountEntitiesWith<CommandRejectedEvent>();
        }

        /// <summary>The reason of this tick's only rejection.</summary>
        private string RejectionReason(SimTestWorld sim)
        {
            Assert.That(Rejections(sim), Is.EqualTo(1));
            return sim.GetSingleton<CommandRejectedEvent>().Reason.ToString();
        }
    }
}
