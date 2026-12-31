using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Roster;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Quests;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;
using Object = UnityEngine.Object;

namespace Pit.Tests.Presentation
{
    /// <summary>The quests' read, shared by the quests window and the group panel's mark.</summary>
    public sealed class QuestsReaderTests
    {
        // Neither alphabetical nor the blob's hash order.
        private static readonly string[] CatalogOrder = { "veteran", "tail_collector", "rat_hunt", "king_slayer" };
        private readonly List<ScriptableObject> _created = new List<ScriptableObject>();
        private SimTestWorld _sim = null!;
        private QuestsReader _reader = null!;

        [SetUp]
        public void SetUp()
        {
            _sim = new SimTestWorld(ticks: 1);
            _sim.DisableDecisions();
            _reader = new QuestsReader(_sim.World, new ContentAssetIndex(Catalog(CatalogOrder.Append("not_in_blob").ToArray())));
        }

        [TearDown]
        public void TearDown()
        {
            _sim.Dispose();
            foreach (var asset in _created)
            {
                Object.DestroyImmediate(asset);
            }

            _created.Clear();
        }

        [Test]
        public void States_TakenReadyTakeableLogFull_LockedAndTakenAndCompletedOneTimeHidden_RepeatableAgainTakeable()
        {
            Assert.That(Rows(Tab.Available), Is.EqualTo(new[] { Row("veteran", QuestState.Takeable), Row("tail_collector", QuestState.Takeable), Row("rat_hunt", QuestState.Takeable) }), "king_slayer waits for rat_hunt");
            Assert.That(Rows(Tab.Taken), Is.Empty);
            Assert.That(Rows(Tab.Completed), Is.Empty);

            _sim.SetLevel(_sim.Hire("hero", "warrior"), 3);
            _sim.TakeQuest("veteran");
            _sim.TakeQuest("tail_collector");
            Assert.That(Rows(Tab.Taken), Is.EqualTo(new[] { Row("veteran", QuestState.Ready), Row("tail_collector", QuestState.Taken) }));
            Assert.That(Rows(Tab.Available), Is.EqualTo(new[] { Row("rat_hunt", QuestState.Takeable) }));
            Assert.That((Snapshot.TakenCount, Snapshot.MaxActive, Snapshot.AnyReady), Is.EqualTo((2, 5, true)));

            _sim.TurnInQuest("veteran");
            Assert.That(Rows(Tab.Taken), Is.EqualTo(new[] { Row("tail_collector", QuestState.Taken) }));
            Assert.That(Rows(Tab.Available), Is.EqualTo(new[] { Row("rat_hunt", QuestState.Takeable) }), "a completed one-time quest is not offered");
            Assert.That(Rows(Tab.Completed), Is.EqualTo(new[] { Row("veteran", QuestState.Completed) }));
            Assert.That(Snapshot.AnyReady, Is.False);

            SetMaxActive(1);
            Assert.That(Rows(Tab.Available), Is.EqualTo(new[] { Row("rat_hunt", QuestState.LogFull) }));

            SetMaxActive(5);
            CompleteInLog("rat_hunt");
            _sim.Tick();
            Assert.That(Rows(Tab.Available), Is.EqualTo(new[] { Row("rat_hunt", QuestState.Takeable), Row("king_slayer", QuestState.Takeable) }), "repeatable again; the chain unlocked");
        }

        /// <summary>One no longer given isn't offered; taken in an old save it is listed until it is claimed, then among the completed.</summary>
        [Test]
        public void Retired_NotOffered_ListedWhileTakenAndCompleted()
        {
            var content = new TestContent().Create();
            content.Quests.Find(quest => quest.Key == "veteran").IsRetired = true;
            using var sim = new SimTestWorld(content, decisions: false, ticks: 1);
            var reader = new QuestsReader(sim.World, new ContentAssetIndex(Catalog(CatalogOrder)));
            reader.Read();
            Assert.That(reader.Snapshot.Value.Available.Select(row => reader.Snapshot.Value.Quests[row.Quest].Id), Is.EqualTo(new[] { new ContentId("tail_collector"), new ContentId("rat_hunt") }));

            sim.SetLevel(sim.Hire("hero", "warrior"), 3);
            sim.EntityManager.GetBuffer<ActiveQuest>(sim.QuestLogEntity).Add(new ActiveQuest { QuestId = new ContentId("veteran") });
            sim.Tick();
            reader.Read();
            Assert.That(reader.Snapshot.Value.Taken.Select(row => (reader.Snapshot.Value.Quests[row.Quest].Id, row.State)), Is.EqualTo(new[] { (new ContentId("veteran"), QuestState.Ready) }));

            sim.TurnInQuest("veteran");
            reader.Read();
            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(reader.Snapshot.Value.Completed.Select(row => reader.Snapshot.Value.Quests[row.Quest].Id), Is.EqualTo(new[] { new ContentId("veteran") }));
        }

        /// <summary>Review Focus 5: a quest the window offers is taken, one it doesn't is refused.</summary>
        [Test]
        public void Available_EqualsWhatTakeQuestSystemTakes()
        {
            AssertOffersWhatIsTaken();

            _sim.SetLevel(_sim.Hire("hero", "warrior"), 3);
            _sim.TakeQuest("veteran");
            _sim.TurnInQuest("veteran");
            _sim.TakeQuest("tail_collector");
            AssertOffersWhatIsTaken();

            CompleteInLog("rat_hunt");
            _sim.Tick();
            AssertOffersWhatIsTaken();

            SetMaxActive(1);
            AssertOffersWhatIsTaken();
        }

        [Test]
        public void Completed_ByFirstCompletionNewestFirst_RepeatableListedOnce()
        {
            var hero = _sim.Hire("hero", "warrior");
            _sim.SendGroup(_sim.CreateGroup(hero), "field");
            _sim.SetLevel(hero, 3);
            ClaimRatHunt(hero);
            _sim.TakeQuest("veteran");
            _sim.TurnInQuest("veteran");
            ClaimRatHunt(hero);

            Assert.That(Rows(Tab.Completed), Is.EqualTo(new[] { Row("veteran", QuestState.Completed), Row("rat_hunt", QuestState.Completed) }));
        }

        [Test]
        public void Completed_RepeatableTakenAgain_ListedInTakenAndCompleted()
        {
            CompleteInLog("rat_hunt");
            _sim.TakeQuest("rat_hunt");

            Assert.That(Rows(Tab.Taken), Is.EqualTo(new[] { Row("rat_hunt", QuestState.Taken) }));
            Assert.That(Rows(Tab.Completed), Is.EqualTo(new[] { Row("rat_hunt", QuestState.Completed) }));
            Assert.That(Rows(Tab.Available).Select(row => row.Id), Has.No.Member(new ContentId("rat_hunt")));
        }

        [Test]
        public void Completed_RepeatableTakeableAgain_ListedInAvailableAndCompleted()
        {
            CompleteInLog("rat_hunt");
            _sim.Tick();

            Assert.That(Rows(Tab.Available), Does.Contain(Row("rat_hunt", QuestState.Takeable)));
            Assert.That(Rows(Tab.Completed), Is.EqualTo(new[] { Row("rat_hunt", QuestState.Completed) }));
            Assert.That(Rows(Tab.Taken), Is.Empty);
        }

        [Test]
        public void MaxActiveQuestsOrBlobChanged_ReadsAgain()
        {
            _sim.TakeQuest("rat_hunt");
            _reader.Read();
            uint version = _reader.Snapshot.Version;

            SetMaxActive(1);
            _reader.Read();
            Assert.That(_reader.Snapshot.Version, Is.Not.EqualTo(version));
            Assert.That(Snapshot.MaxActive, Is.EqualTo(1));
            Assert.That(Rows(Tab.Available).Select(row => row.State), Is.All.EqualTo(QuestState.LogFull));

            var definitions = new TestContent().Create();
            definitions.Quests.RemoveAll(quest => quest.Key == "veteran");
            var blob = new ContentBlobBuilder().Build(definitions);
            var shipped = _sim.GetSingleton<ContentDatabase>();
            try
            {
                _sim.SetSingleton(new ContentDatabase { Blob = blob });
                version = _reader.Snapshot.Version;
                _reader.Read();
                Assert.That(_reader.Snapshot.Version, Is.Not.EqualTo(version));
                Assert.That(Snapshot.Quests.Select(quest => quest.Id), Has.No.Member(new ContentId("veteran")));
                Assert.That(Rows(Tab.Available).Select(row => row.Id), Is.EqualTo(new[] { new ContentId("tail_collector") }));
            }
            finally
            {
                _sim.SetSingleton(shipped);
                blob.Dispose();
            }
        }

        [Test]
        public void Rows_InCatalogOrder()
        {
            CompleteInLog("rat_hunt");
            _sim.Tick();
            _reader.Read();
            Assert.That(Snapshot.Quests.Select(quest => quest.Id), Is.EqualTo(CatalogOrder.Select(key => new ContentId(key))), "a catalog quest the blob lacks is left out");
            Assert.That(Rows(Tab.Available).Select(row => row.Id), Is.EqualTo(CatalogOrder.Select(key => new ContentId(key))));

            foreach (var key in CatalogOrder.Reverse())
            {
                _sim.TakeQuest(key);
            }

            Assert.That(_sim.ActiveQuests.Select(quest => quest.QuestId), Is.EqualTo(CatalogOrder.Reverse().Select(key => new ContentId(key))), "taken in reverse");
            Assert.That(Rows(Tab.Taken).Select(row => row.Id), Is.EqualTo(CatalogOrder.Select(key => new ContentId(key))));
        }

        [Test]
        public void Progress_FromActiveQuestBuffer_AsShown()
        {
            _sim.TakeQuest("tail_collector");
            _sim.Give(_sim.Stash, "rat_tail", 2);
            _sim.Tick();
            Assert.That(TakenRow("tail_collector").Progress, Is.EqualTo(new int4(0, 2, 0, 0)));

            // Written outside the systems, in the world's current version: read again all the same.
            var active = _sim.EntityManager.GetBuffer<ActiveQuest>(_sim.QuestLogEntity);
            active[0] = new ActiveQuest { QuestId = active[0].QuestId, Progress = new int4(2, 3, 0, 0) };
            _reader.Read();
            active = _sim.EntityManager.GetBuffer<ActiveQuest>(_sim.QuestLogEntity);
            active[0] = new ActiveQuest { QuestId = active[0].QuestId, Progress = new int4(2, 2, 0, 0) };
            var row = TakenRow("tail_collector");
            Assert.That((row.Progress, row.State), Is.EqualTo((new int4(2, 2, 0, 0), QuestState.Taken)), "a second write in the same version");

            var tails = Quest("tail_collector");
            Assert.That(tails.Objectives, Is.EqualTo(new[]
            {
                new QuestObjective(QuestObjectiveKind.Kill, new ContentId("rat"), default, default, 2),
                new QuestObjective(QuestObjectiveKind.BringItems, default, default, new ContentId("rat_tail"), 3),
            }));
            Assert.That((tails.IsRepeatable, tails.RewardGold, tails.RewardSlots, tails.RewardItems.Count), Is.EqualTo((true, 40, 0, 0)));
            var hunt = Quest("rat_hunt");
            Assert.That(hunt.Objectives, Is.EqualTo(new[] { new QuestObjective(QuestObjectiveKind.Kill, new ContentId("rat"), new ContentId("field"), default, 3) }));
            Assert.That(hunt.RewardItems, Is.EqualTo(new[] { new QuestReward(new ContentId("rage_potion"), 1) }));
            var king = Quest("king_slayer");
            Assert.That((king.IsRepeatable, king.RewardGold, king.RewardSlots, king.RewardFreeHires), Is.EqualTo((false, 100, 1, 0)));
        }

        /// <summary>Review Focus 3: a steady frame reads and allocates nothing, with quests taken of every kind.</summary>
        [Test]
        public void Unchanged_SkipsRead_NoAllocation_WithAQuestTaken_OverTicks()
        {
            var hero = _sim.Hire("hero", "warrior");
            _sim.SetLevel(hero, 2);
            _sim.TakeQuest("rat_hunt");
            _sim.TakeQuest("tail_collector");
            _sim.TakeQuest("veteran");
            _sim.Give(_sim.Stash, "rat_tail", 1);
            _sim.Tick();
            _reader.Read();
            _reader.Read();
            uint version = _reader.Snapshot.Version;
            Assert.That(TakenRow("tail_collector").Progress.y, Is.EqualTo(1));

            for (int i = 0; i < 5; i++)
            {
                _sim.Tick();
                Assert.That(() => _reader.Read(), Is.Not.AllocatingGCMemory(), $"tick {i}");
                Assert.That(_reader.Snapshot.Version, Is.EqualTo(version), $"tick {i}");
            }

            _sim.Give(_sim.Stash, "rat_tail", 1);
            _sim.Tick();
            _reader.Read();
            Assert.That(_reader.Snapshot.Version, Is.Not.EqualTo(version), "a quest's progress moved");
            Assert.That(TakenRow("tail_collector").Progress.y, Is.EqualTo(2));
        }

        private enum Tab
        {
            Taken,
            Available,
            Completed,
        }

        private QuestsSnapshot Snapshot => _reader.Snapshot.Value;

        private (ContentId Id, QuestState State) Row(string key, QuestState state)
        {
            return (new ContentId(key), state);
        }

        /// <summary>The tab's rows after a read.</summary>
        private List<(ContentId Id, QuestState State)> Rows(Tab tab)
        {
            _reader.Read();
            var rows = tab switch
            {
                Tab.Taken => Snapshot.Taken,
                Tab.Available => Snapshot.Available,
                _ => Snapshot.Completed,
            };
            return rows.Select(row => (Snapshot.Quests[row.Quest].Id, row.State)).ToList();
        }

        private QuestRow TakenRow(string key)
        {
            _reader.Read();
            return Snapshot.Taken.Single(row => Snapshot.Quests[row.Quest].Id == new ContentId(key));
        }

        private QuestFacts Quest(string key)
        {
            return Snapshot.Quests.Single(quest => quest.Id == new ContentId(key));
        }

        /// <summary>For every quest of the catalog, a take is refused exactly when the read doesn't offer it as Takeable; the log is left as it was.</summary>
        private void AssertOffersWhatIsTaken()
        {
            foreach (var key in CatalogOrder)
            {
                var id = new ContentId(key);
                bool isOffered = Rows(Tab.Available).Contains((id, QuestState.Takeable));
                bool wasTaken = _sim.ActiveQuests.Any(quest => quest.QuestId == id);

                _sim.TakeQuest(key);

                bool isTaken = _sim.CountEntitiesWith<CommandRejectedEvent>() == 0;
                Assert.That(isTaken, Is.EqualTo(isOffered), key);
                if (isTaken && !wasTaken)
                {
                    _sim.AbandonQuest(key);
                }
            }
        }

        private void ClaimRatHunt(Entity hero)
        {
            _sim.TakeQuest("rat_hunt");
            for (int i = 0; i < 3; i++)
            {
                var enemy = _sim.SpawnEnemy("rat", "field", new float2(3.5f + i, 5.5f));
                _sim.EntityManager.AddComponentData(_sim.EntityManager.CreateEntity(), new DamageRequest { Target = enemy, Source = hero, Amount = PointReads.Hundredths(10000) });
            }

            _sim.Tick();
            _sim.TurnInQuest("rat_hunt");
            Assert.That(_sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(0), "claimed");
        }

        private void CompleteInLog(string key)
        {
            _sim.EntityManager.GetBuffer<CompletedQuest>(_sim.QuestLogEntity).Add(new CompletedQuest { QuestId = new ContentId(key) });
        }

        private void SetMaxActive(int count)
        {
            var config = _sim.GetSingleton<SimConfig>();
            config.MaxActiveQuests = count;
            _sim.SetSingleton(config);
        }

        private ContentCatalog Catalog(string[] questKeys)
        {
            var catalog = Create<ContentCatalog>("catalog");
            foreach (var key in questKeys)
            {
                catalog.Assets.Add(Create<QuestAsset>(key));
            }

            return catalog;
        }

        private T Create<T>(string name) where T : ScriptableObject
        {
            var asset = ScriptableObject.CreateInstance<T>();
            asset.name = name;
            _created.Add(asset);
            return asset;
        }
    }
}
