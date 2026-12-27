using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Progression;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Skills
{
    /// <summary>
    /// Raising a known skill's level (Plan 06 M3 Task 4) on the levelled test content: strike's level 2 takes a character
    /// level 2 and 100 gold, its level 3 a level 3, 200 gold and a Rare spellbook (LevelledContent).
    /// </summary>
    public sealed class RaiseSkillLevelTests
    {
        private const string Strike = LevelledContent.Strike;
        private const string Book = "rare_spellbook";

        [Test]
        public void Raise_PaysAndRaises()
        {
            using var sim = Levelled();
            var hero = sim.Hire("a", "warrior");
            sim.SetKnownLevel(hero, Strike, 1);
            sim.SetLevel(hero, 3);
            sim.Gold = 1000;
            sim.Give(hero, Book, 2);

            sim.Raise(hero, Strike);
            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(sim.KnownLevel(hero, Strike), Is.EqualTo(2));
            Assert.That(sim.Gold, Is.EqualTo(900));
            Assert.That(Books(sim, hero), Is.EqualTo(2), "level 2 takes no book");

            sim.Raise(hero, Strike);
            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(sim.KnownLevel(hero, Strike), Is.EqualTo(3));
            Assert.That(sim.Gold, Is.EqualTo(700));
            Assert.That(Books(sim, hero), Is.EqualTo(1));
        }

        /// <summary>Battle cry is a starting skill, on no Learnable list: a known skill with a next level is raised all the same.</summary>
        [Test]
        public void Raise_StartingSkill_NotOnLearnable_Raises()
        {
            using var sim = Levelled();
            var hero = sim.Hire("a", "warrior");
            sim.SetLevel(hero, 2);
            sim.Gold = 100;

            sim.Raise(hero, "battle_cry");

            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(sim.KnownLevel(hero, "battle_cry"), Is.EqualTo(2));
            Assert.That(sim.Gold, Is.EqualTo(0));
        }

        [Test]
        public void Raise_AtMax_Refused()
        {
            using var sim = Levelled();
            var hero = sim.Hire("a", "warrior");
            sim.SetKnownLevel(hero, Strike, 3);
            sim.SetLevel(hero, 10);
            sim.Gold = 1000;
            sim.Give(hero, Book, 1);

            sim.Raise(hero, Strike);

            Assert.That(RejectionReason(sim), Is.EqualTo("The skill is at its maximum level."));
            Assert.That(sim.KnownLevel(hero, Strike), Is.EqualTo(3));
            Assert.That(sim.Gold, Is.EqualTo(1000));

            // A skill of one level is at its maximum from the start.
            sim.Gold = 1000;
            sim.Learn(hero, "pack_mule");
            sim.Raise(hero, "pack_mule");
            Assert.That(RejectionReason(sim), Is.EqualTo("The skill is at its maximum level."));
        }

        [Test]
        public void Raise_Unknown_Refused()
        {
            using var sim = Levelled();
            var hero = sim.Hire("a", "warrior");
            sim.SetLevel(hero, 10);
            sim.Gold = 1000;

            sim.Raise(hero, Strike);
            Assert.That(RejectionReason(sim), Is.EqualTo("The skill is not known."));
            sim.Raise(hero, "no_such_skill");
            Assert.That(RejectionReason(sim), Is.EqualTo("The skill is not known."));
            sim.Raise(sim.Stash, "battle_cry");
            Assert.That(RejectionReason(sim), Is.EqualTo("Only a character can raise skills."));

            Assert.That(sim.Gold, Is.EqualTo(1000));
        }

        [Test]
        public void Raise_Dead_Refused()
        {
            using var sim = Levelled();
            var dead = sim.CreateDeadMember();
            sim.SetLevel(dead, 10);
            sim.Gold = 1000;

            sim.Raise(dead, "battle_cry");

            Assert.That(RejectionReason(sim), Is.EqualTo("A dead character can't raise skills."));
            Assert.That(sim.KnownLevel(dead, "battle_cry"), Is.EqualTo(1));
            Assert.That(sim.Gold, Is.EqualTo(1000));
        }

        [Test]
        public void Raise_LevelTooLow_Refused()
        {
            using var sim = Levelled();
            var hero = sim.Hire("a", "warrior");
            sim.Gold = 1000;

            sim.Raise(hero, "battle_cry");

            Assert.That(RejectionReason(sim), Is.EqualTo("The character's level is too low."));
            Assert.That(sim.KnownLevel(hero, "battle_cry"), Is.EqualTo(1));
            Assert.That(sim.Gold, Is.EqualTo(1000));
        }

        [Test]
        public void Raise_NoGold_Refused()
        {
            using var sim = Levelled();
            var hero = sim.Hire("a", "warrior");
            sim.SetLevel(hero, 2);
            sim.Gold = 99;

            sim.Raise(hero, "battle_cry");

            Assert.That(RejectionReason(sim), Is.EqualTo("Not enough gold."));
            Assert.That(sim.KnownLevel(hero, "battle_cry"), Is.EqualTo(1));
            Assert.That(sim.Gold, Is.EqualTo(99));
        }

        /// <summary>The book comes from the character's own inventory anywhere, from the stash only in the hub, as learning's does.</summary>
        [Test]
        public void Raise_BookFromStashInHubOnly()
        {
            using var sim = Levelled();
            var hero = sim.Hire("a", "warrior");
            var group = sim.CreateGroup(hero);
            sim.SetKnownLevel(hero, Strike, 2);
            sim.SetLevel(hero, 3);
            sim.Gold = 1000;
            sim.Give(sim.Stash, Book, 1);
            sim.SendGroup(group, "arena");

            sim.Raise(hero, Strike);
            Assert.That(RejectionReason(sim), Is.EqualTo("The skill book is missing."));
            Assert.That(sim.KnownLevel(hero, Strike), Is.EqualTo(2));
            Assert.That(Books(sim, sim.Stash), Is.EqualTo(1));
            Assert.That(sim.Gold, Is.EqualTo(1000));

            sim.Recall(group);
            sim.Raise(hero, Strike);
            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(sim.KnownLevel(hero, Strike), Is.EqualTo(3));
            Assert.That(Books(sim, sim.Stash), Is.EqualTo(0));
            Assert.That(sim.Gold, Is.EqualTo(800));
        }

        /// <summary>A refused raise only reads: the stash, the bag, the known skills and the wallet keep their change versions.</summary>
        [Test]
        public void Raise_Refused_MovesNoChangeVersion()
        {
            using var sim = new SimTestWorld(new LevelledContent().Create(), ticks: 1);
            var hero = sim.Hire("a", "warrior");
            sim.SetKnownLevel(hero, Strike, 2);
            sim.SetLevel(hero, 3);
            sim.Gold = 1000;
            sim.Give(sim.Stash, "rat_tail", 3);
            sim.Give(hero, "rat_tail", 3);
            sim.Tick();
            sim.Queue(new RaiseSkillLevelRequest { Character = hero, SkillId = new ContentId(Strike) });
            uint stash = sim.ChangeVersionOf<InventorySlot>(sim.Stash);
            uint bag = sim.ChangeVersionOf<InventorySlot>(hero);
            uint known = sim.ChangeVersionOf<KnownSkill>(hero);
            uint wallet = WalletVersion(sim);

            sim.Tick();

            Assert.That(RejectionReason(sim), Is.EqualTo("The skill book is missing."));
            Assert.That(sim.ChangeVersionOf<InventorySlot>(sim.Stash), Is.EqualTo(stash), "the stash");
            Assert.That(sim.ChangeVersionOf<InventorySlot>(hero), Is.EqualTo(bag), "the bag");
            Assert.That(sim.ChangeVersionOf<KnownSkill>(hero), Is.EqualTo(known), "the known skills");
            Assert.That(WalletVersion(sim), Is.EqualTo(wallet), "the wallet");
        }

        /// <summary>A raised passive gives its new level's modifiers in the tick of the raise.</summary>
        [Test]
        public void Raise_Passive_StatsAtOnce()
        {
            using var sim = Levelled();
            var hero = sim.Hire("a", "warrior");
            sim.SetLevel(hero, 3);
            sim.Gold = 500;
            sim.Learn(hero, "toughness");
            // Level 3 base MaxHp is 120; +10 percent.
            Assert.That(sim.EntityManager.MaxHealthOf(hero), Is.EqualTo(132), "precondition");

            sim.Raise(hero, "toughness");

            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(sim.EntityManager.MaxHealthOf(hero), Is.EqualTo(138), "+15 percent");
            Assert.That(sim.Gold, Is.EqualTo(0));
        }

        /// <summary>Two raises of one skill in a tick: in order, each paid on its own; both paid, two levels.</summary>
        [Test]
        public void Raise_TwiceSameTick_EachPaid()
        {
            using var sim = Levelled();
            var hero = sim.Hire("a", "warrior");
            sim.SetLevel(hero, 3);
            sim.Gold = 300;
            sim.Give(hero, Book, 1);
            sim.SetKnownLevel(hero, Strike, 1);
            var request = new RaiseSkillLevelRequest { Character = hero, SkillId = new ContentId(Strike) };
            sim.Queue(request);
            sim.Queue(request);
            sim.Queue(request);

            sim.Tick();

            Assert.That(RejectionReason(sim), Is.EqualTo("The skill is at its maximum level."));
            Assert.That(sim.KnownLevel(hero, Strike), Is.EqualTo(3));
            Assert.That(sim.Gold, Is.EqualTo(0));
            Assert.That(Books(sim, hero), Is.EqualTo(0));
        }

        private SimTestWorld Levelled()
        {
            return new SimTestWorld(new LevelledContent().Create());
        }

        private uint WalletVersion(SimTestWorld sim)
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<PlayerWallet>());
            var wallets = sim.EntityManager.GetComponentTypeHandle<PlayerWallet>(true);
            return sim.EntityManager.GetChunk(query.GetSingletonEntity()).GetChangeVersion(ref wallets);
        }

        private int Books(SimTestWorld sim, Entity owner)
        {
            return sim.EntityManager.GetBuffer<InventorySlot>(owner).AsNativeArray().Where(slot => slot.ItemId == new ContentId(Book)).Sum(slot => slot.Count);
        }

        private StatBlock Stats(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.StatsInPoints(unit);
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
