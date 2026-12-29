using System;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Quests;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Quests
{
    /// <summary>
    /// A quest an NPC gives (NpcContent): taken and claimed only by a living character beside the guard, its reward items into that
    /// character's bag, locked. It asks for one rat tail, brought from the stash, and gives two healing potions.
    /// </summary>
    public sealed class NpcQuestTests
    {
        private const string Quest = NpcContent.Quest;
        private const string Potion = NpcContent.Reward;
        private const string BagFull = "The bag is full. Unload it to the stash first.";
        private const string FarFromGiver = "Walk up to who gives the quest first.";

        private readonly NpcContent _npcs = new NpcContent();
        /// <summary>The cell beside the guard, towards the entry.</summary>
        private readonly float2 _beside = new float2(5.5f, 1.5f);

        [Test]
        public void Take_BesideTheGiver_Taken()
        {
            using var sim = new SimTestWorld(_npcs.Create());
            var hero = _npcs.Crew(sim).Single();
            sim.Teleport(hero, _beside);

            sim.TakeQuest(Quest, hero);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(sim.ActiveQuests.Single().QuestId, Is.EqualTo(new ContentId(Quest)));
        }

        [Test]
        public void Take_NotBesideTheGiver_ChangesNothing([Values] Away away)
        {
            using var sim = new SimTestWorld(_npcs.Create());
            var crew = _npcs.Crew(sim, 2);
            var character = Send(sim, crew[0], away);
            var before = new Belongings(sim);

            sim.TakeQuest(Quest, character);

            before.AssertRefused(FarFromGiver);
        }

        [Test]
        public void Claim_NotBesideTheGiver_ChangesNothing([Values] Away away)
        {
            using var sim = new SimTestWorld(_npcs.Create());
            var crew = _npcs.Crew(sim, 2);
            Finish(sim, crew[0]);
            var character = Send(sim, crew[0], away);
            var before = new Belongings(sim);

            sim.TurnInQuest(Quest, character);

            before.AssertRefused(FarFromGiver);
        }

        /// <summary>The potions come into the claimer's bag, locked, so an unload leaves them there; the tail leaves the stash.</summary>
        [Test]
        public void Claim_RewardArrivesLockedInTheClaimersBag()
        {
            using var sim = new SimTestWorld(_npcs.Create());
            var crew = _npcs.Crew(sim, 2);
            Finish(sim, crew[0]);

            sim.TurnInQuest(Quest, crew[0]);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            var slot = Bag(sim, crew[0]).Single(held => held.ItemId == new ContentId(Potion));
            Assert.That((slot.Count, slot.IsLocked), Is.EqualTo((2, true)));
            Assert.That(sim.CountOf(crew[1], Potion) + sim.CountOf(sim.Stash, Potion), Is.Zero, "nobody else's");
            Assert.That(sim.CountOf(sim.Stash, "rat_tail"), Is.Zero);
            Assert.That(sim.CompletedQuests, Is.EqualTo(new[] { new ContentId(Quest) }));

            sim.Unload(crew[0]);
            Assert.That(sim.CountOf(crew[0], Potion), Is.EqualTo(2), "an unload leaves it");
        }

        [Test]
        public void Claim_ToppedUpStack_BecomesLocked()
        {
            using var sim = new SimTestWorld(_npcs.Create());
            var hero = _npcs.Crew(sim).Single();
            Finish(sim, hero);
            Clear(sim, hero);
            sim.Put(sim.InventoryOf(hero), 3, Potion, 5);
            sim.Put(sim.InventoryOf(hero), 4, "leather", 5);

            sim.TurnInQuest(Quest, hero);

            var bag = Bag(sim, hero);
            Assert.That((bag[3].Count, bag[3].IsLocked), Is.EqualTo((7, true)));
            Assert.That(bag[4].IsLocked, Is.False, "another stack");
        }

        /// <summary>Refused with nothing changed, the brought tail in the stash included, and claimed after the quick unload.</summary>
        [Test]
        public void Claim_BagFull_ChangesNothing_GoesThroughAfterAnUnload([Values(false, true)] bool isSameTick)
        {
            using var sim = new SimTestWorld(_npcs.Create());
            var hero = _npcs.Crew(sim).Single();
            Finish(sim, hero);
            Fill(sim, hero, 0);
            var before = new Belongings(sim);

            sim.TurnInQuest(Quest, hero);
            before.AssertRefused(BagFull);

            if (isSameTick)
            {
                sim.Queue(new UnloadInventoryRequest { Character = hero });
            }
            else
            {
                sim.Unload(hero);
            }

            sim.TurnInQuest(Quest, hero);
            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(sim.CountOf(hero, Potion), Is.EqualTo(2));
        }

        /// <summary>The first of two rewards fits and the second doesn't: the first is taken back, its stack's lock too.</summary>
        [Test]
        public void Claim_OneOfTwoRewardsFits_ChangesNothing()
        {
            var content = _npcs.Create();
            content.Quests.Find(quest => quest.Key == Quest).RewardItems.Add(new QuestRewardDefinition { Item = "leather_cap", Count = 1 });
            using var sim = new SimTestWorld(content);
            var hero = _npcs.Crew(sim).Single();
            Finish(sim, hero);
            Fill(sim, hero, 1);
            sim.Put(sim.InventoryOf(hero), 0, Potion, 5);
            var before = new Belongings(sim);

            sim.TurnInQuest(Quest, hero);

            before.AssertRefused(BagFull);
        }

        [Test]
        public void Claim_NotFinished_ChangesNothing()
        {
            using var sim = new SimTestWorld(_npcs.Create());
            var hero = _npcs.Crew(sim).Single();
            sim.Teleport(hero, _beside);
            sim.TakeQuest(Quest, hero);
            var before = new Belongings(sim);

            sim.TurnInQuest(Quest, hero);

            before.AssertRefused(QuestRefusals.NotFinished);
        }

        /// <summary>Two characters claim it in one tick: whoever was hired first gets the reward, the other hears that it is gone.</summary>
        [Test]
        public void TwoClaimsInOneTick_TheFirstHiredGetsIt([Values(false, true)] bool isReversed)
        {
            using var sim = new SimTestWorld(_npcs.Create());
            var crew = _npcs.Crew(sim, 2);
            Finish(sim, crew[0]);
            sim.Teleport(crew[1], new float2(7.5f, 1.5f));

            foreach (var character in isReversed ? crew.Reverse() : crew)
            {
                sim.Queue(new TurnInQuestRequest { QuestId = new ContentId(Quest), Character = character });
            }

            sim.Tick();

            Assert.That(sim.CountOf(crew[0], Potion), Is.EqualTo(2));
            Assert.That(sim.CountOf(crew[1], Potion), Is.Zero);
            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { QuestRefusals.NotTaken }));
        }

        /// <summary>An NPC of two places gives the same quest at both.</summary>
        [Test]
        public void GiverInTwoPlaces_EitherWorks()
        {
            var content = _npcs.Create();
            _npcs.Stand(content, NpcContent.Guard, new int2(2, 8));
            using var sim = new SimTestWorld(content);
            var hero = _npcs.Crew(sim).Single();
            sim.Teleport(hero, new float2(3.5f, 8.5f));

            sim.TakeQuest(Quest, hero);
            sim.Give(sim.Stash, "rat_tail", 1);
            sim.Teleport(hero, _beside);
            sim.TurnInQuest(Quest, hero);

            Assert.That(sim.CompletedQuests, Is.EqualTo(new[] { new ContentId(Quest) }));
        }

        [Test]
        public void Abandon_FromAfar_Works()
        {
            using var sim = new SimTestWorld(_npcs.Create());
            var hero = _npcs.Crew(sim).Single();
            Finish(sim, hero);
            sim.Teleport(hero, new float2(1.5f, 8.5f));

            sim.AbandonQuest(Quest);

            Assert.That(sim.ActiveQuests, Is.Empty);
        }

        /// <summary>A quest of the board asks for nobody, and its reward goes into the stash.</summary>
        [Test]
        public void QuestWithoutAGiver_WorksFromAnywhere()
        {
            var content = _npcs.Create();
            content.Quests.Find(quest => quest.Key == Quest).Giver = null;
            using var sim = new SimTestWorld(content, ticks: 1);

            sim.TakeQuest(Quest);
            sim.Give(sim.Stash, "rat_tail", 1);
            sim.TurnInQuest(Quest);

            var held = sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash, true).AsNativeArray().ToArray().Single(slot => slot.ItemId == new ContentId(Potion));
            Assert.That((held.Count, held.IsLocked), Is.EqualTo((2, false)));
        }

        /// <summary>The character beside the guard with its quest taken and what it asks for in the stash.</summary>
        private void Finish(SimTestWorld sim, Entity hero)
        {
            sim.Teleport(hero, _beside);
            sim.TakeQuest(Quest, hero);
            sim.Give(sim.Stash, "rat_tail", 1);
            sim.Tick();
        }

        private Entity Send(SimTestWorld sim, Entity hero, Away away)
        {
            switch (away)
            {
                case Away.FarOff:
                    sim.Teleport(hero, new float2(1.5f, 8.5f));
                    return hero;
                case Away.Dead:
                    sim.Teleport(hero, _beside);
                    sim.RequestDamage(hero, 100_000);
                    sim.Tick();
                    Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(hero), Is.True, "precondition: dead");
                    return hero;
                case Away.InTheHub:
                    return sim.Hire("idle", "warrior");
                default:
                    return Entity.Null;
            }
        }

        private InventorySlot[] Bag(SimTestWorld sim, Entity character)
        {
            return sim.EntityManager.GetBuffer<InventorySlot>(character, true).AsNativeArray().ToArray();
        }

        private void Clear(SimTestWorld sim, Entity character)
        {
            var bag = sim.EntityManager.GetBuffer<InventorySlot>(character);
            for (int i = 0; i < bag.Length; i++)
            {
                bag[i] = default;
            }
        }

        /// <summary>Unlocked caps in every slot of the bag from this one on.</summary>
        private void Fill(SimTestWorld sim, Entity character, int from)
        {
            Clear(sim, character);
            for (int i = from; i < Bag(sim, character).Length; i++)
            {
                sim.Put(sim.InventoryOf(character), i, "leather_cap", 1);
            }
        }

        public enum Away
        {
            FarOff,
            Dead,
            InTheHub,
            Nobody,
        }
    }
}
