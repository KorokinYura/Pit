using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Roster;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Quests;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.Tests.Presentation
{
    /// <summary>
    /// What a guard with two quests talks about. The first one ("report") lies before the second ("letter") in the catalog; the second
    /// has words for every state.
    /// </summary>
    public sealed class NpcQuestsTests
    {
        private const string First = NpcContent.Quest;
        private const string Second = "letter";
        private readonly ContentId _guard = new ContentId(NpcContent.Guard);
        private readonly List<ScriptableObject> _created = new List<ScriptableObject>();
        private SimTestWorld _sim = null!;
        private QuestsReader _reader = null!;
        private NpcQuests _quests = null!;
        private QuestAsset _first = null!;
        private QuestAsset _second = null!;
        private Entity _hero;

        [SetUp]
        public void CreateWorld()
        {
            var npcs = new NpcContent();
            var content = npcs.Create();
            npcs.AddQuest(content, Second, NpcContent.Guard);
            _sim = new SimTestWorld(content, decisions: false);
            _first = Create<QuestAsset>(First);
            _second = Create<QuestAsset>(Second);
            foreach (var quest in new[] { _first, _second })
            {
                quest.OfferLines.AddRange(new[] { $"{quest.name} offered", "Will you?" });
                quest.MetLines.Add($"{quest.name} met");
                quest.DoneLines.Add($"{quest.name} done");
            }

            var catalog = Create<ContentCatalog>("catalog");
            catalog.Assets.Add(_first);
            catalog.Assets.Add(_second);
            var assets = new ContentAssetIndex(catalog);
            _reader = new QuestsReader(_sim.World, assets);
            _quests = new NpcQuests(_reader, assets);
            _hero = npcs.Crew(_sim)[0];
            _sim.Teleport(_hero, NpcContent.Place - new float2(1f, 0f));
        }

        [TearDown]
        public void DisposeWorld()
        {
            _sim.Dispose();
            foreach (var asset in _created)
            {
                Object.DestroyImmediate(asset);
            }

            _created.Clear();
        }

        /// <summary>First the ready one, then the offered, then the taken.</summary>
        [Test]
        public void Order_ReadyThenOfferedThenTaken()
        {
            AssertTalksOf(First, QuestState.Takeable, "report offered", "Will you?");

            _sim.TakeQuest(First, _hero);
            AssertTalksOf(Second, QuestState.Takeable, "letter offered", "Will you?");

            _sim.TakeQuest(Second, _hero);
            AssertTalksOf(First, QuestState.Taken, "report met");

            // Both ask for one tail.
            _sim.Give(_sim.Stash, "rat_tail", 1);
            _sim.Tick();
            AssertTalksOf(First, QuestState.Ready, "report done");
        }

        [Test]
        public void ReadyOne_BeforeAnOfferedOneEarlierInTheCatalog()
        {
            _sim.TakeQuest(Second, _hero);
            _sim.Give(_sim.Stash, "rat_tail", 1);
            _sim.Tick();

            AssertTalksOf(Second, QuestState.Ready, "letter done");
        }

        [Test]
        public void FullLog_StillOffers()
        {
            var config = _sim.GetSingleton<SimConfig>();
            config.MaxActiveQuests = 0;
            _sim.SetSingleton(config);

            AssertTalksOf(First, QuestState.LogFull, "report offered", "Will you?");
        }

        [Test]
        public void TakenWithoutMetLines_TheOffersAgain()
        {
            _first.MetLines.Clear();
            _sim.TakeQuest(First, _hero);
            _second.OfferLines.Clear();

            AssertTalksOf(First, QuestState.Taken, "report offered", "Will you?");
        }

        /// <summary>A quest that is only claimed at the NPC has nothing to say before, yet a walk to it is worth the while.</summary>
        [Test]
        public void WithoutWordsForItsState_LeftOut_ButAtHand()
        {
            foreach (var quest in new[] { _first, _second })
            {
                quest.OfferLines.Clear();
                quest.MetLines.Clear();
            }

            _sim.TakeQuest(First, _hero);
            _reader.Read();

            Assert.That(_quests.TryFind(_guard, out _), Is.False);
            Assert.That(_quests.HasAny(_guard), Is.True);
        }

        [Test]
        public void AnotherNpc_NoId_AndNothingLeft_HaveNone()
        {
            _reader.Read();
            Assert.That(_quests.HasAny(new ContentId("somebody")), Is.False);
            Assert.That(_quests.TryFind(new ContentId("somebody"), out _), Is.False);
            // The board's quests have no giver.
            Assert.That(_quests.HasAny(default), Is.False);

            foreach (var key in new[] { First, Second })
            {
                _sim.EntityManager.GetBuffer<CompletedQuest>(_sim.QuestLogEntity).Add(new CompletedQuest { QuestId = new ContentId(key) });
            }

            _reader.Read();
            Assert.That(_quests.HasAny(_guard), Is.False);
            Assert.That(_quests.TryFind(_guard, out _), Is.False);
        }

        /// <summary>It says nothing of a quest nobody has the level for, and offers it once somebody does.</summary>
        [Test]
        public void NeedsLevel_NotOffered_UntilReached()
        {
            var npcs = new NpcContent();
            var content = npcs.Create();
            content.Quests.Find(quest => quest.Key == First).RequiredLevel = 3;
            using var sim = new SimTestWorld(content, decisions: false);
            var catalog = Create<ContentCatalog>("catalog");
            catalog.Assets.Add(_first);
            var assets = new ContentAssetIndex(catalog);
            var reader = new QuestsReader(sim.World, assets);
            var quests = new NpcQuests(reader, assets);
            var hero = npcs.Crew(sim)[0];
            sim.SetLevel(hero, 2);
            reader.Read();
            Assert.That(reader.Snapshot.Value.Available, Has.Count.EqualTo(1), "precondition: listed");

            Assert.That(quests.HasAny(_guard), Is.False, "not worth a walk");
            Assert.That(quests.TryFind(_guard, out _), Is.False);
            Assert.That(quests.TryFindQuest(new ContentId(First), out _), Is.False);

            sim.SetLevel(hero, 3);
            reader.Read();
            Assert.That(quests.TryFind(_guard, out var row), Is.True);
            Assert.That((quests.FactsOf(row).Id, row.State), Is.EqualTo((new ContentId(First), QuestState.Takeable)));
            Assert.That(quests.HasAny(_guard), Is.True);
        }

        private void AssertTalksOf(string key, QuestState state, params string[] lines)
        {
            _reader.Read();
            Assert.That(_quests.TryFind(_guard, out var row), Is.True);
            Assert.That((_quests.FactsOf(row).Id, row.State), Is.EqualTo((new ContentId(key), state)));
            Assert.That(_quests.LinesOf(row).ToArray(), Is.EqualTo(lines));
        }

        private T Create<T>(string key) where T : ScriptableObject
        {
            var asset = ScriptableObject.CreateInstance<T>();
            asset.name = key;
            _created.Add(asset);
            return asset;
        }
    }
}
