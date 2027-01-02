using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Roster;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Quests;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Content
{
    /// <summary>
    /// The shipped quests a new game can take (demo-story.md): each can be reached and finished with what the opened locations hold,
    /// and those of the fields are played through by requests.
    /// </summary>
    public sealed class ShippedQuestTests
    {
        private const string Start = "outpost";
        private const string FieldsKey = "fields";
        private const string Marta = "marta";
        private const string Potion = "heal_potion";

        private readonly ContentDefinitions _content = new ShippedContent().Create();
        private readonly NpcContent _npcs = new NpcContent();

        [Test]
        public void QuestsOfTheFields_WhoGivesThem_WhatTheyWaitFor()
        {
            var quests = _content.Quests.Where(quest => !quest.IsTraining && !quest.IsRetired);

            Assert.That(quests.Select(quest => (quest.Key, quest.Giver, quest.Requires, quest.RequiredLevel, quest.IsRepeatable)), Is.EqualTo(new (string, string?, string?, int, bool)[]
            {
                ("bread_for_an_army", null, "two_is_a_company", 5, false),
                ("meat_will_do", null, "bread_for_an_army", 6, false),
                ("boars_again", null, "bread_for_an_army", 0, true),
                ("nobodys_dogs", Marta, "something_to_hold", 0, false),
                ("tusks_for_the_fence", Marta, "something_to_hold", 0, false),
            }));
        }

        /// <summary>From a new game, quest by quest: what one opens or gives serves the next ones.</summary>
        [Test]
        public void EveryLiveQuest_CanBeReachedAndFinished()
        {
            var left = _content.Quests.Where(quest => !quest.IsRetired).ToList();
            var done = new List<QuestDefinition>();
            var open = new HashSet<string> { Start };
            List<QuestDefinition> next;
            do
            {
                AddFoundByWalking(open);
                next = left.Where(quest => CanBeDone(quest, done, open)).ToList();
                left.RemoveAll(next.Contains);
                done.AddRange(next);
                open.UnionWith(next.SelectMany(quest => quest.OpensLocations));
            }
            while (next.Count > 0);

            Assert.That(left.Select(quest => quest.Key), Is.Empty);
        }

        /// <summary>
        /// Through the training step by step, up to all of it done, as an old save has it: the quests window offers no quest whose giver stands
        /// only in closed locations, and Marta's two from the step on that opens the fields.
        /// </summary>
        [Test]
        public void QuestsOfAnNpc_ListedOnlyOnceTheirGiverCanBeReached()
        {
            using var sim = new SimTestWorld(_content, decisions: false, enemyDecisions: false, ticks: 1);
            var reader = new QuestsReader(sim.World, new ContentAssetIndex(new ShippedContent().LoadCatalog()));
            var open = new HashSet<string> { Start };
            var claimed = new List<QuestDefinition>();
            QuestDefinition? next;
            do
            {
                AddFoundByWalking(open);
                next = _content.Quests.Find(quest => quest.IsTraining && (claimed.Count == 0 ? string.IsNullOrEmpty(quest.Requires) : quest.Requires == claimed[^1].Key));
                var active = sim.EntityManager.GetBuffer<ActiveQuest>(sim.QuestLogEntity);
                active.Clear();
                if (next != null)
                {
                    active.Add(new ActiveQuest { QuestId = new ContentId(next.Key) });
                }

                reader.Read();
                var snapshot = reader.Snapshot.Value;
                var listed = snapshot.Available.Select(row => _content.Quests.Find(quest => new ContentId(quest.Key) == snapshot.Quests[row.Quest].Id)).Where(quest => quest.Giver != null).ToList();
                var people = _content.Locations.Where(location => open.Contains(location.Key)).SelectMany(location => location.Npcs).Select(npc => npc.Key).ToList();
                string step = next?.Key ?? "after the training";
                Assert.That(listed.Where(quest => !people.Contains(quest.Giver!)).Select(quest => quest.Key), Is.Empty, step);
                Assert.That(listed.Count(quest => quest.Giver == Marta), Is.EqualTo(open.Contains(FieldsKey) ? 2 : 0), step);
                if (next != null)
                {
                    claimed.Add(next);
                    open.UnionWith(next.OpensLocations);
                    sim.EntityManager.GetBuffer<CompletedQuest>(sim.QuestLogEntity).Add(new CompletedQuest { QuestId = new ContentId(next.Key) });
                }
            }
            while (next != null);

            Assert.That(claimed, Has.Count.EqualTo(_content.Quests.Count(quest => quest.IsTraining)), "the whole training");
            Assert.That(open, Does.Contain(FieldsKey), "it opens the fields");
        }

        /// <summary>The chain goes on from the fields: with the meat brought the old forest opens, with nothing else of theirs.</summary>
        [Test]
        public void MeatWillDo_OpensTheOldForest()
        {
            var opening = _content.Quests.Where(quest => quest.OpensLocations.Contains("old_forest")).Select(quest => quest.Key);

            Assert.That(opening, Is.EqualTo(new[] { "meat_will_do" }));
            Assert.That(_content.Quests.Single(quest => quest.Key == "meat_will_do").OpensLocations, Is.EqualTo(new[] { "old_forest" }));
        }

        /// <summary>
        /// After the training, in the fields: refused one level below its own, taken at it, done and claimed. A board's reward is in the wallet
        /// and the stash, Marta's items are in the bag of whoever claims, locked.
        /// </summary>
        [TestCase("bread_for_an_army", "boar", 20, 300, 0)]
        [TestCase("meat_will_do", "boar_meat", 30, 400, 0)]
        [TestCase("boars_again", "boar", 15, 120, 0)]
        [TestCase("nobodys_dogs", "wild_dog", 15, 250, 3)]
        [TestCase("tusks_for_the_fence", "boar_tusk", 8, 200, 0)]
        public void QuestOfTheFields_TakenDoneAndClaimed(string key, string asked, int count, int gold, int potions)
        {
            var quest = _content.Quests.Find(candidate => candidate.Key == key);
            using var sim = new SimTestWorld(_content, decisions: false, enemyDecisions: false, ticks: 1);
            var hero = sim.Hire("Bran", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), FieldsKey);
            var completed = sim.EntityManager.GetBuffer<CompletedQuest>(sim.QuestLogEntity);
            foreach (var before in _content.Quests.Where(other => other.IsTraining || other.Key == quest.Requires))
            {
                completed.Add(new CompletedQuest { QuestId = new ContentId(before.Key) });
            }

            var speaker = Entity.Null;
            if (quest.Giver != null)
            {
                speaker = hero;
                sim.Teleport(hero, sim.LocalPosition(_npcs.Find(sim, quest.Giver)) + new float2(1f, 0f));
            }

            if (quest.RequiredLevel > 0)
            {
                sim.SetLevel(hero, quest.RequiredLevel - 1);
                sim.TakeQuest(key, speaker);
                Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { QuestRefusals.NeedsLevel }));
                sim.SetLevel(hero, quest.RequiredLevel);
            }

            sim.TakeQuest(key, speaker);
            Assert.That(sim.RejectionReasons(), Is.Empty);

            Bring(sim, hero, quest.Objectives.Single(), asked, count - 1);
            sim.TurnInQuest(key, speaker);
            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { QuestRefusals.NotFinished }), "one short");
            Bring(sim, hero, quest.Objectives.Single(), asked, 1);
            long goldBefore = sim.Gold;
            int held = sim.CountOf(hero, Potion);
            int stored = sim.CountOf(sim.Stash, Potion);

            sim.TurnInQuest(key, speaker);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(sim.CompletedQuests, Has.Member(new ContentId(key)));
            Assert.That(sim.Gold - goldBefore, Is.EqualTo(gold));
            Assert.That((sim.CountOf(hero, Potion) - held, sim.CountOf(sim.Stash, Potion) - stored), Is.EqualTo((potions, 0)));
            Assert.That(sim.CountOf(sim.Stash, asked), Is.Zero, "what was brought is taken");
            var bag = sim.EntityManager.GetBuffer<InventorySlot>(hero, true).AsNativeArray().ToArray();
            Assert.That(bag.Where(slot => slot.ItemId == new ContentId(Potion) && potions > 0).Select(slot => slot.IsLocked), Has.All.True);

            sim.TakeQuest(key, speaker);
            Assert.That(sim.RejectionReasons(), Is.EqualTo(quest.IsRepeatable ? Array.Empty<string>() : new[] { QuestRefusals.Completed }), "again");
        }

        /// <summary>An offer and a word of thanks each; what the board gives nobody says.</summary>
        [Test]
        public void MartasQuests_HaveHerWords()
        {
            var quests = new ShippedContent().LoadCatalog().Assets.OfType<QuestAsset>().Where(quest => quest.Giver != null && quest.Giver.name == Marta).ToList();

            Assert.That(quests, Has.Count.EqualTo(2));
            foreach (var quest in quests)
            {
                Assert.That((quest.OfferLines.Count, quest.DoneLines.Count), Is.EqualTo((1, 1)), quest.name);
            }
        }

        /// <summary>Kills them, or puts them into the stash.</summary>
        private void Bring(SimTestWorld sim, Entity hero, QuestObjectiveDefinition objective, string asked, int count)
        {
            Assert.That(objective.Enemy ?? objective.Item, Is.EqualTo(asked));
            if (objective.Kind == QuestObjectiveKind.BringItems)
            {
                sim.Give(sim.Stash, asked, count);
                sim.Tick();
                return;
            }

            for (int i = 0; i < count; i++)
            {
                var enemy = sim.SpawnEnemy(asked, FieldsKey, sim.LocalPosition(hero) + new float2(2f, 0f));
                sim.RequestDamage(enemy, 100_000, source: hero);
                sim.Tick(2);
            }
        }

        /// <summary>The locations behind the passages a walk through the open ones finds.</summary>
        private void AddFoundByWalking(HashSet<string> open)
        {
            var found = _content.Locations.Where(location => open.Contains(location.Key)).SelectMany(location => location.Passages).Where(passage => passage.IsFoundByWalking).Select(passage => passage.Target);
            open.UnionWith(found.ToList());
        }

        private bool CanBeDone(QuestDefinition quest, List<QuestDefinition> done, HashSet<string> open)
        {
            var places = _content.Locations.Where(location => open.Contains(location.Key)).ToList();
            var people = places.SelectMany(location => location.Npcs).Select(npc => npc.Key).ToList();
            bool isOffered = (string.IsNullOrEmpty(quest.Requires) || done.Exists(other => other.Key == quest.Requires))
                && (quest.Giver == null || people.Contains(quest.Giver));
            return isOffered && quest.Objectives.TrueForAll(objective => objective.Kind switch
            {
                QuestObjectiveKind.Kill or QuestObjectiveKind.HitEnemy => places.Exists(place => (objective.Location == null || place.Key == objective.Location) && Lives(objective.Enemy!, place)),
                QuestObjectiveKind.TalkTo => people.Contains(objective.Npc!),
                QuestObjectiveKind.BringItems or QuestObjectiveKind.WearItem or QuestObjectiveKind.Craft => IsFound(objective.Item!, done, places),
                QuestObjectiveKind.Visit => open.Contains(objective.Location!),
                _ => true,
            });
        }

        private bool Lives(string enemy, LocationDefinition place)
        {
            return place.SpawnZones.Exists(zone => zone.Enemy == enemy);
        }

        /// <summary>A quest done before gives it, or an enemy of an open location drops it.</summary>
        private bool IsFound(string item, List<QuestDefinition> done, List<LocationDefinition> places)
        {
            var tables = _content.Enemies.Where(enemy => places.Exists(place => Lives(enemy.Key, place))).Select(enemy => enemy.LootTable).ToList();
            return done.Exists(quest => quest.RewardItems.Exists(reward => reward.Item == item))
                || _content.LootTables.Exists(table => tables.Contains(table.Key) && table.Entries.Exists(entry => entry.Item == item && entry.ChancePermille > 0));
        }
    }
}
