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
    /// and those of the fields and of the old forest are played through by requests.
    /// </summary>
    public sealed class ShippedQuestTests
    {
        private const string Start = "outpost";
        private const string FieldsKey = "fields";
        private const string ForestKey = "old_forest";
        private const string DenKey = "pack_leader_den";
        private const string Marta = "marta";
        private const string Hask = "hask";
        private const string Lure = "wolf_lure";
        private const string Steel = "greywatch_steel";
        private const string Potion = "heal_potion";

        private readonly ContentDefinitions _content = new ShippedContent().Create();
        private readonly NpcContent _npcs = new NpcContent();

        [Test]
        public void QuestsAfterTheTraining_WhoGivesThem_WhatTheyWaitFor()
        {
            var quests = _content.Quests.Where(quest => !quest.IsTraining && !quest.IsRetired);

            Assert.That(quests.Select(quest => (quest.Key, quest.Giver, quest.Requires, quest.RequiredLevel, quest.IsRepeatable)), Is.EqualTo(new (string, string?, string?, int, bool)[]
            {
                ("bread_for_an_army", null, "two_is_a_company", 5, false),
                ("meat_will_do", null, "bread_for_an_army", 6, false),
                ("boars_again", null, "bread_for_an_army", 0, true),
                ("nobodys_dogs", Marta, "something_to_hold", 0, false),
                ("tusks_for_the_fence", Marta, "something_to_hold", 0, false),
                ("timber", null, "meat_will_do", 8, false),
                ("the_pack_leader", null, "timber", 0, false),
                ("wolves_again", null, "timber", 0, true),
                ("webs_in_the_crowns", Hask, "meat_will_do", 8, false),
                ("winter_coats", Hask, "meat_will_do", 9, false),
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
                Assert.That(listed.Count(quest => quest.Giver == Hask), Is.Zero, step);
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
        /// The chain of the old forest, each quest taken only with the one before claimed: the forest, then the den with a key, its
        /// leader, and the wolves as often as one likes, a key each time.
        /// </summary>
        [Test]
        public void ChainOfTheForest_ClaimedStepByStep_ItsKeysAndOpenings()
        {
            using var sim = new SimTestWorld(_content, decisions: false, enemyDecisions: false, ticks: 1);
            sim.CloseLocation(ForestKey);
            sim.CloseLocation(DenKey);
            var hero = sim.Hire("Bran", "warrior");
            sim.SetLevel(hero, 8);
            sim.SendGroup(sim.CreateGroup(hero), FieldsKey);
            var completed = sim.EntityManager.GetBuffer<CompletedQuest>(sim.QuestLogEntity);
            foreach (var before in _content.Quests.Where(quest => quest.IsTraining || quest.Key == "bread_for_an_army"))
            {
                completed.Add(new CompletedQuest { QuestId = new ContentId(before.Key) });
            }

            AssertNeedsTheOneBefore("timber");
            Play("meat_will_do");
            Assert.That(sim.OpenOf(ForestKey, DenKey), Is.EqualTo(new[] { ForestKey }));

            AssertNeedsTheOneBefore("the_pack_leader");
            AssertNeedsTheOneBefore("wolves_again");
            Play("timber");
            Assert.That(sim.OpenOf(ForestKey, DenKey), Is.EqualTo(new[] { ForestKey, DenKey }));
            Assert.That(sim.CountOf(sim.Stash, Lure), Is.EqualTo(1));

            Play("the_pack_leader");
            Assert.That(sim.CountOf(sim.Stash, Lure), Is.EqualTo(1), "no key for the next one");
            Play("wolves_again");
            Play("wolves_again");
            Assert.That(sim.CountOf(sim.Stash, Lure), Is.EqualTo(3));

            void AssertNeedsTheOneBefore(string key)
            {
                sim.TakeQuest(key);
                Assert.That(sim.RejectionReasons(), Is.Not.Empty, $"{key} too early");
            }

            void Play(string key)
            {
                var objective = _content.Quests.Find(quest => quest.Key == key).Objectives.Single();
                sim.TakeQuest(key);
                Assert.That(sim.RejectionReasons(), Is.Empty, $"{key} taken");
                Bring(sim, hero, FieldsKey, objective, (objective.Enemy ?? objective.Item)!, objective.Count);
                sim.TurnInQuest(key);
                Assert.That(sim.RejectionReasons(), Is.Empty, $"{key} claimed");
            }
        }

        /// <summary>
        /// After the training, in the fields: refused one level below its own, taken at it, done and claimed. A board's reward is in the wallet
        /// and the stash, an NPC's items are in the bag of whoever claims, locked.
        /// </summary>
        [TestCase("bread_for_an_army", "boar", 20, 300, 0)]
        [TestCase("meat_will_do", "boar_meat", 30, 400, 0)]
        [TestCase("boars_again", "boar", 15, 120, 0)]
        [TestCase("nobodys_dogs", "wild_dog", 15, 250, 3)]
        [TestCase("tusks_for_the_fence", "boar_tusk", 8, 200, 0)]
        public void QuestOfTheFields_TakenDoneAndClaimed(string key, string asked, int count, int gold, int potions)
        {
            AssertTakenDoneAndClaimed(key, FieldsKey, asked, count, gold, Potion, potions);
        }

        /// <summary>The same in the old forest.</summary>
        [TestCase("timber", "wolf", 40, 500, Lure, 1)]
        [TestCase("the_pack_leader", "pack_leader", 1, 1500, Lure, 0)]
        [TestCase("wolves_again", "wolf", 30, 300, Lure, 1)]
        [TestCase("webs_in_the_crowns", "spider", 25, 300, Steel, 1)]
        [TestCase("winter_coats", "bear_hide", 5, 400, Steel, 1)]
        public void QuestOfTheForest_TakenDoneAndClaimed(string key, string asked, int count, int gold, string item, int items)
        {
            AssertTakenDoneAndClaimed(key, ForestKey, asked, count, gold, item, items);
        }

        private void AssertTakenDoneAndClaimed(string key, string location, string asked, int count, int gold, string item, int items)
        {
            var quest = _content.Quests.Find(candidate => candidate.Key == key);
            using var sim = new SimTestWorld(_content, decisions: false, enemyDecisions: false, ticks: 1);
            var hero = sim.Hire("Bran", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), location);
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

            Bring(sim, hero, location, quest.Objectives.Single(), asked, count - 1);
            sim.TurnInQuest(key, speaker);
            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { QuestRefusals.NotFinished }), "one short");
            Bring(sim, hero, location, quest.Objectives.Single(), asked, 1);
            long goldBefore = sim.Gold;
            int held = sim.CountOf(hero, item);
            int stored = sim.CountOf(sim.Stash, item);

            sim.TurnInQuest(key, speaker);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(sim.CompletedQuests, Has.Member(new ContentId(key)));
            Assert.That(sim.Gold - goldBefore, Is.EqualTo(gold));
            Assert.That((sim.CountOf(hero, item) - held, sim.CountOf(sim.Stash, item) - stored), Is.EqualTo(quest.Giver != null ? (items, 0) : (0, items)));
            Assert.That(sim.CountOf(sim.Stash, asked), Is.Zero, "what was brought is taken");
            var bag = sim.EntityManager.GetBuffer<InventorySlot>(hero, true).AsNativeArray().ToArray();
            Assert.That(bag.Where(slot => slot.ItemId == new ContentId(item) && items > 0).Select(slot => slot.IsLocked), Has.All.True);

            sim.TakeQuest(key, speaker);
            Assert.That(sim.RejectionReasons(), Is.EqualTo(quest.IsRepeatable ? Array.Empty<string>() : new[] { QuestRefusals.Completed }), "again");
        }

        /// <summary>An offer, in two lines where one would be too long for the window, and a word of thanks; what the board gives nobody says.</summary>
        [TestCase(Marta)]
        [TestCase(Hask)]
        public void QuestsOfAnNpc_HaveTheirWords(string giver)
        {
            var quests = new ShippedContent().LoadCatalog().Assets.OfType<QuestAsset>().Where(quest => quest.Giver != null && quest.Giver.name == giver).ToList();

            Assert.That(quests, Has.Count.EqualTo(2));
            foreach (var quest in quests)
            {
                Assert.That((quest.OfferLines.Count, quest.DoneLines.Count), Is.EqualTo((quest.name == "webs_in_the_crowns" ? 2 : 1, 1)), quest.name);
            }
        }

        /// <summary>Kills them beside the hero, or puts them into the stash.</summary>
        private void Bring(SimTestWorld sim, Entity hero, string location, QuestObjectiveDefinition objective, string asked, int count)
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
                var enemy = sim.SpawnEnemy(asked, location, sim.LocalPosition(hero) + new float2(2f, 0f));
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
            // A boss's den takes a key, which the quests and places before it have to give.
            places = places.Where(place => string.IsNullOrEmpty(place.KeyItem) || IsFound(place.KeyItem!, done, places)).ToList();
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
