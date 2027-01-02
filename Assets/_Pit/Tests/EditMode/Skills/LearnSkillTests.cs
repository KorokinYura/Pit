using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Skills
{
    public sealed class LearnSkillTests
    {
        private const int HelmetSlot = 2;

        [Test]
        public void Hire_KnowsClassSkills()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");

            Assert.That(Known(sim, hero), Is.EqualTo(new[] { new ContentId("battle_cry") }));
        }

        [Test]
        public void Learn_PassiveExpandsInventory()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Gold = 500;

            sim.Learn(hero, "pack_mule");

            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(hero).Length, Is.EqualTo(30));
            Assert.That(sim.Gold, Is.EqualTo(0));
            Assert.That(Known(sim, hero), Does.Contain(new ContentId("pack_mule")));
        }

        [Test]
        public void Learn_StatPassive_RaisesStats()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.SetLevel(hero, 2);
            sim.Gold = 300;

            sim.Learn(hero, "toughness");

            Assert.That(Rejections(sim), Is.EqualTo(0));
            // Level 2 base MaxHp is 110; +10 percent.
            Assert.That(sim.EntityManager.MaxHealthOf(hero), Is.EqualTo(121));
            Assert.That(sim.Gold, Is.EqualTo(0));

            var group = sim.CreateGroup(hero);
            sim.SendGroup(group, "arena");
            sim.Recall(group);

            Assert.That(sim.EntityManager.MaxHealthOf(hero), Is.EqualTo(121));
        }

        [Test]
        public void StatPassive_StacksWithEquipment()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.SetLevel(hero, 2);
            sim.Gold = 300;
            sim.Learn(hero, "toughness");

            sim.Equip(hero, "leather_cap", HelmetSlot);
            sim.Tick();

            Assert.That(sim.EntityManager.GetComponentData<FinalStats>(hero).Value.MaxHp, Is.EqualTo((110 + 5) * 110), "in hundredths");
            Assert.That(Modifiers(sim, hero).Count(modifier => modifier.SourceSkillId == new ContentId("toughness")), Is.EqualTo(1));
        }

        [Test]
        public void Learn_Free_NeedsOnlyLevel()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Gold = 100;
            sim.SetLevel(hero, 2);

            sim.Learn(hero, "second_wind");
            Assert.That(RejectionReason(sim), Is.EqualTo("The character's level is too low."));

            sim.SetLevel(hero, 3);
            sim.Learn(hero, "second_wind");

            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(Known(sim, hero), Does.Contain(new ContentId("second_wind")));
            Assert.That(sim.Gold, Is.EqualTo(100));
        }

        [Test]
        public void Learn_Book_TakenFromStash()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.SetLevel(hero, 5);

            sim.Learn(hero, "whirlwind");
            Assert.That(RejectionReason(sim), Is.EqualTo("The skill book is missing."));

            sim.Give(sim.Stash, "rare_spellbook", 1);
            sim.Learn(hero, "whirlwind");

            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(Known(sim, hero), Does.Contain(new ContentId("whirlwind")));
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash).AsNativeArray().Any(slot => slot.ItemId == new ContentId("rare_spellbook")), Is.False);
        }

        [Test]
        public void Learn_SameBook_ServesSkillsOfDifferentClasses()
        {
            using var sim = new SimTestWorld();
            var warrior = sim.Hire("a", "warrior");
            var cleric = sim.Hire("b", "cleric");
            sim.SetLevel(warrior, 5);
            sim.Give(sim.Stash, "rare_spellbook", 2);

            sim.Learn(warrior, "whirlwind");
            sim.Learn(cleric, "second_wind");

            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(Known(sim, warrior), Does.Contain(new ContentId("whirlwind")));
            Assert.That(Known(sim, cleric), Does.Contain(new ContentId("second_wind")));
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash).AsNativeArray().Any(slot => slot.ItemId == new ContentId("rare_spellbook")), Is.False);
        }

        [Test]
        public void Learn_Book_OneTakenEvenFromLockedStack()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.SetLevel(hero, 5);
            sim.Put(sim.InventoryOf(sim.Stash), 0, "rare_spellbook", 2, isLocked: true);

            sim.Learn(hero, "whirlwind");

            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash)[0].Count, Is.EqualTo(1));
        }

        [Test]
        public void Learn_PackMule_KeepsFilledSlots()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Gold = 500;
            sim.Put(sim.InventoryOf(hero), 19, "rat_tail", 5);

            sim.Learn(hero, "pack_mule");
            // Tops up the old stack, then fills the other 29 slots, the 10 new ones included.
            sim.Give(hero, "rat_tail", 994 + 29 * 999);

            var slots = sim.EntityManager.GetBuffer<InventorySlot>(hero);
            Assert.That(slots.Length, Is.EqualTo(30));
            Assert.That(slots[19].Count, Is.EqualTo(999));
            Assert.That(slots[29].Count, Is.EqualTo(999));
        }

        [Test]
        public void Learn_InHubGroup_Allowed()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Gold = 500;
            sim.CreateGroup(hero);

            sim.Learn(hero, "pack_mule");

            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(Known(sim, hero), Does.Contain(new ContentId("pack_mule")));
        }

        [Test]
        public void HealSkill_UsedOnlyBelowThreshold()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.SetLevel(hero, 3);
            sim.Learn(hero, "second_wind");
            sim.SetSkillBarSlot(hero, 1, "second_wind", null, true);
            sim.SendGroup(sim.CreateGroup(hero), "arena");

            // Level 3 MaxHp is 120 and the threshold 50 percent.
            SetHealth(sim, hero, 70);
            sim.Tick(5);
            Assert.That(Health(sim, hero), Is.EqualTo(70));

            SetHealth(sim, hero, 50);
            sim.Tick(3);
            Assert.That(Health(sim, hero), Is.EqualTo(50 + 36));
        }

        [Test]
        public void Learn_NotEnoughGold_Rejected()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Gold = 499;

            sim.Learn(hero, "pack_mule");

            Assert.That(RejectionReason(sim), Is.EqualTo("Not enough gold."));
            Assert.That(sim.Gold, Is.EqualTo(499));
            Assert.That(Known(sim, hero), Has.No.Member(new ContentId("pack_mule")));
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(hero).Length, Is.EqualTo(20));
        }

        [Test]
        public void Learn_AlreadyKnown_Rejected()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Gold = 1000;
            sim.Learn(hero, "pack_mule");

            sim.Learn(hero, "pack_mule");

            Assert.That(RejectionReason(sim), Is.EqualTo("The skill is already known."));
            Assert.That(sim.Gold, Is.EqualTo(500));
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(hero).Length, Is.EqualTo(30));
        }

        [Test]
        public void Learn_InLocation_Applied()
        {
            using var sim = new SimTestWorld();
            var hero = sim.HireInArena();
            sim.Gold = 500;

            sim.Learn(hero, "pack_mule");

            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(Known(sim, hero), Does.Contain(new ContentId("pack_mule")));
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(hero).Length, Is.EqualTo(30));
            Assert.That(sim.Gold, Is.EqualTo(0));
        }

        [Test]
        public void Learn_InLocation_BookOnlyInStash_Refused()
        {
            using var sim = new SimTestWorld();
            var hero = sim.HireInArena();
            sim.SetLevel(hero, 5);
            sim.Give(sim.Stash, "rare_spellbook", 1);

            sim.Learn(hero, "whirlwind");

            Assert.That(RejectionReason(sim), Is.EqualTo("The skill book is missing."));
            Assert.That(Known(sim, hero), Has.No.Member(new ContentId("whirlwind")));
            Assert.That(Books(sim, sim.Stash), Is.EqualTo(1));
        }

        [Test]
        public void Learn_BookInBoth_OwnTaken()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.SetLevel(hero, 5);
            sim.Give(sim.Stash, "rare_spellbook", 1);
            sim.Give(hero, "rare_spellbook", 1);

            sim.Learn(hero, "whirlwind");

            Assert.That(Known(sim, hero), Does.Contain(new ContentId("whirlwind")));
            Assert.That(Books(sim, hero), Is.EqualTo(0));
            Assert.That(Books(sim, sim.Stash), Is.EqualTo(1));
        }

        [Test]
        public void Learn_BookInLockedInventorySlot_Taken()
        {
            using var sim = new SimTestWorld();
            var hero = sim.HireInArena();
            sim.SetLevel(hero, 5);
            sim.Put(sim.InventoryOf(hero), 3, "rare_spellbook", 2, isLocked: true);

            sim.Learn(hero, "whirlwind");

            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(Known(sim, hero), Does.Contain(new ContentId("whirlwind")));
            var slot = sim.EntityManager.GetBuffer<InventorySlot>(hero)[3];
            Assert.That(slot.Count, Is.EqualTo(1));
            Assert.That(slot.IsLocked, Is.True);
        }

        /// <summary>A double click on Learn: the second request pays nothing.</summary>
        [Test]
        public void Learn_TwiceSameTick_SecondRefusedAlreadyKnown()
        {
            using var sim = new SimTestWorld();
            var hero = sim.HireInArena();
            sim.SetLevel(hero, 5);
            sim.Give(hero, "rare_spellbook", 2);
            var request = new LearnSkillRequest { Character = hero, SkillId = new ContentId("whirlwind") };
            sim.Queue(request);
            sim.Queue(request);

            sim.Tick();

            Assert.That(RejectionReason(sim), Is.EqualTo("The skill is already known."));
            Assert.That(Known(sim, hero).Count(skill => skill == new ContentId("whirlwind")), Is.EqualTo(1));
            Assert.That(Books(sim, hero), Is.EqualTo(1));
        }

        /// <summary>In a location the living learn and the dead don't, with everything the skill takes at hand.</summary>
        [Test]
        public void Learn_DeadMember_Refused()
        {
            using var sim = new SimTestWorld();
            var dead = sim.CreateDeadMember();
            var living = sim.FindCharacter("b");
            sim.Gold = 1000;
            int slots = sim.EntityManager.GetBuffer<InventorySlot>(dead).Length;

            sim.Learn(dead, "pack_mule");

            Assert.That(RejectionReason(sim), Is.EqualTo("A dead character can't learn skills."));
            Assert.That(Known(sim, dead), Has.No.Member(new ContentId("pack_mule")));
            Assert.That(sim.Gold, Is.EqualTo(1000));
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(dead).Length, Is.EqualTo(slots));

            sim.Learn(living, "pack_mule");
            Assert.That(Known(sim, living), Does.Contain(new ContentId("pack_mule")), "the living fellow");
        }

        [Test]
        public void Learn_NotLearnableOrNotCharacter_Rejected()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Gold = 1000;

            sim.Learn(hero, "bite");
            Assert.That(RejectionReason(sim), Is.EqualTo("This class can't learn this skill."), "foreign");
            sim.Learn(hero, "battle_cry");
            Assert.That(RejectionReason(sim), Is.EqualTo("This class can't learn this skill."), "class skill");
            sim.Learn(sim.Stash, "pack_mule");
            Assert.That(RejectionReason(sim), Is.EqualTo("Only a character can learn skills."));

            Assert.That(sim.Gold, Is.EqualTo(1000));
        }

        [Test]
        public void Learn_SameTick_OrderedByCharacter()
        {
            using var sim = new SimTestWorld();
            var first = sim.Hire("a", "warrior");
            var second = sim.Hire("b", "warrior");
            sim.Gold = 500;

            // Both want pack_mule for all the gold; the earlier hire goes first, whatever the request order.
            foreach (var character in new[] { second, first })
            {
                var request = sim.EntityManager.CreateEntity();
                sim.EntityManager.AddComponentData(request, new LearnSkillRequest { Character = character, SkillId = new ContentId("pack_mule") });
            }

            sim.Tick();

            Assert.That(Known(sim, first), Does.Contain(new ContentId("pack_mule")));
            Assert.That(Known(sim, second), Has.No.Member(new ContentId("pack_mule")));
            Assert.That(RejectionReason(sim), Is.EqualTo("Not enough gold."));
        }

        [Test]
        public void SetBarSlot_LearnedSkillAllowed_PassiveRejected()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Gold = 500;
            sim.SetLevel(hero, 3);
            sim.Learn(hero, "second_wind");
            sim.Learn(hero, "pack_mule");

            sim.SetSkillBarSlot(hero, 1, "second_wind", null, true);
            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(sim.EntityManager.GetBuffer<SkillBarSlot>(hero)[1].SkillId, Is.EqualTo(new ContentId("second_wind")));

            sim.SetSkillBarSlot(hero, 2, "pack_mule", null, true);
            Assert.That(RejectionReason(sim), Is.EqualTo("The character can't put this skill on its bar."), "passive");
            sim.SetSkillBarSlot(hero, 2, "whirlwind", null, true);
            Assert.That(RejectionReason(sim), Is.EqualTo("The character can't put this skill on its bar."), "not learned");
        }

        [Test]
        public void Learn_ActiveSkill_NotPlacedOnBar()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.SetLevel(hero, 3);

            sim.Learn(hero, "second_wind");

            var bar = sim.EntityManager.GetBuffer<SkillBarSlot>(hero).AsNativeArray();
            Assert.That(bar.Any(slot => slot.SkillId == new ContentId("second_wind")), Is.False);
        }

        [Test]
        public void Build_LearnableData()
        {
            using var blob = new ContentBlobBuilder().Build(new TestContent().Create());
            ref var warrior = ref blob.Value.Classes[blob.Value.FindClass(new ContentId("warrior"))];
            var whirlwind = warrior.Learnable[warrior.FindLearnable(new ContentId("whirlwind"))];
            ref var toughness = ref blob.Value.Skills[blob.Value.FindSkill(new ContentId("toughness"))];
            ref var packMule = ref blob.Value.Skills[blob.Value.FindSkill(new ContentId("pack_mule"))];

            Assert.That(warrior.Learnable.Length, Is.EqualTo(4));
            Assert.That(whirlwind.Needs.Level, Is.EqualTo(5));
            Assert.That(whirlwind.Needs.GoldCost, Is.EqualTo(0));
            Assert.That(whirlwind.Needs.BookItemId, Is.EqualTo(new ContentId("rare_spellbook")));
            Assert.That(warrior.FindLearnable(new ContentId("battle_cry")), Is.EqualTo(-1));
            Assert.That(toughness.IsPassive, Is.True);
            Assert.That(toughness.AtLevel(1).PassiveModifiers[0].Percent, Is.EqualTo(10));
            Assert.That(toughness.AtLevel(1).PassiveModifiers[0].SourceSkillId, Is.EqualTo(new ContentId("toughness")));
            Assert.That(packMule.InventorySlotBonus, Is.EqualTo(10));
            Assert.That(blob.Value.Items[blob.Value.FindItem(new ContentId("rare_spellbook"))].Rarity, Is.EqualTo(ItemRarity.Rare));
            Assert.That(blob.Value.Items[blob.Value.FindItem(new ContentId("rat_tail"))].Rarity, Is.EqualTo(ItemRarity.Common));
        }

        /// <summary>A class may start with a passive that a hire's stats and bag don't have to count.</summary>
        [Test]
        public void Build_PassiveInClassSkills_OneOfTheHandsTaken()
        {
            var definitions = new TestContent().Create();
            Class(definitions, "warrior").Skills.Add("dual_wield");

            using var blob = new ContentBlobBuilder().Build(definitions);

            Assert.That(blob.Value.Classes[blob.Value.FindClass(new ContentId("warrior"))].HasStartingSkill(new ContentId("dual_wield")), Is.True);
        }

        /// <summary>One that changes stats or the bag's size is only learned; a basic attack, an enemy's skill and a consumable's are never passive.</summary>
        [Test]
        public void Build_PassiveWhereItCantWork_Throws()
        {
            var withSlots = new TestContent().Create();
            Class(withSlots, "warrior").Skills.Add("pack_mule");
            var withStats = new TestContent().Create();
            Class(withStats, "warrior").Skills.Add("toughness");
            var asBasicAttack = new TestContent().Create();
            Class(asBasicAttack, "warrior").BasicAttackSkill = "pack_mule";
            var onEnemy = new TestContent().Create();
            onEnemy.Enemies.Find(enemy => enemy.Key == "rat").Skills.Add("dual_wield");
            var enemyBasicAttack = new TestContent().Create();
            enemyBasicAttack.Enemies.Find(enemy => enemy.Key == "rat").BasicAttackSkill = "toughness";
            var useSkill = new TestContent().Create();
            useSkill.Items.Find(item => item.Key == "rage_potion").UseSkill = "toughness";

            Assert.That(() => new ContentBlobBuilder().Build(withSlots), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("'warrior'").And.Message.Contains("'pack_mule'"));
            Assert.That(() => new ContentBlobBuilder().Build(withStats), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("'warrior'").And.Message.Contains("'toughness'"));
            Assert.That(() => new ContentBlobBuilder().Build(asBasicAttack), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("warrior"));
            Assert.That(() => new ContentBlobBuilder().Build(onEnemy), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("rat"));
            Assert.That(() => new ContentBlobBuilder().Build(enemyBasicAttack), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("rat"));
            Assert.That(() => new ContentBlobBuilder().Build(useSkill), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("rage_potion"));
        }

        [Test]
        public void Build_BadLearnable_Throws()
        {
            var classSkill = Learnable(new LearnableSkillDefinition { Skill = "battle_cry", Level = 1 });
            var twice = Learnable(new LearnableSkillDefinition { Skill = "pack_mule", Level = 1 });
            var basicAttack = Learnable(new LearnableSkillDefinition { Skill = "slash", Level = 1 });
            Class(basicAttack, "warrior").Skills.Remove("slash");
            var levelZero = Learnable(new LearnableSkillDefinition { Skill = "bite", Level = 0 });
            var negativeCost = Learnable(new LearnableSkillDefinition { Skill = "bite", Level = 1, GoldCost = -1 });
            var notABook = Learnable(new LearnableSkillDefinition { Skill = "bite", Level = 1, Book = "rat_tail" });

            foreach (var definitions in new[] { classSkill, twice, basicAttack, levelZero, negativeCost, notABook })
            {
                Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("warrior"));
            }

            var unknownSkill = Learnable(new LearnableSkillDefinition { Skill = "missing_skill", Level = 1 });
            var unknownBook = Learnable(new LearnableSkillDefinition { Skill = "bite", Level = 1, Book = "missing_book" });
            Assert.That(() => new ContentBlobBuilder().Build(unknownSkill), Throws.TypeOf<KeyNotFoundException>().With.Message.Contains("missing_skill"));
            Assert.That(() => new ContentBlobBuilder().Build(unknownBook), Throws.TypeOf<KeyNotFoundException>().With.Message.Contains("missing_book"));
        }

        [Test]
        public void Build_BadPassiveData_Throws()
        {
            var activeWithModifiers = new TestContent().Create();
            Skill(activeWithModifiers, "slash").PassiveModifiers.Add(new StatModifier { Stat = StatType.Attack, Flat = 1 });
            var activeWithSlots = new TestContent().Create();
            Skill(activeWithSlots, "slash").InventorySlotBonus = 1;
            var negativeSlots = new TestContent().Create();
            Skill(negativeSlots, "pack_mule").InventorySlotBonus = -1;

            Assert.That(() => new ContentBlobBuilder().Build(activeWithModifiers), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("slash"));
            Assert.That(() => new ContentBlobBuilder().Build(activeWithSlots), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("slash"));
            Assert.That(() => new ContentBlobBuilder().Build(negativeSlots), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("pack_mule"));
        }

        /// <summary>A refused learning only reads: the stash, the bag, the known skills and the wallet keep their change versions.</summary>
        [Test]
        public void Learn_BookMissing_StashVersionUnchanged()
        {
            using var sim = new SimTestWorld(ticks: 1);
            var hero = sim.Hire("a", "warrior");
            sim.SetLevel(hero, 5);
            sim.Give(sim.Stash, "rat_tail", 3);
            sim.Tick();
            sim.Queue(new LearnSkillRequest { Character = hero, SkillId = new ContentId("whirlwind") });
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

        private uint WalletVersion(SimTestWorld sim)
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<PlayerWallet>());
            var wallets = sim.EntityManager.GetComponentTypeHandle<PlayerWallet>(true);
            return sim.EntityManager.GetChunk(query.GetSingletonEntity()).GetChangeVersion(ref wallets);
        }

        /// <summary>Test content whose warrior can also learn one more skill.</summary>
        private ContentDefinitions Learnable(LearnableSkillDefinition learnable)
        {
            var definitions = new TestContent().Create();
            Class(definitions, "warrior").Learnable.Add(learnable);
            return definitions;
        }

        private ClassDefinition Class(ContentDefinitions definitions, string key)
        {
            return definitions.Classes.Find(characterClass => characterClass.Key == key);
        }

        private SkillDefinition Skill(ContentDefinitions definitions, string key)
        {
            return definitions.Skills.Find(skill => skill.Key == key);
        }

        private ContentId[] Known(SimTestWorld sim, Entity character)
        {
            return sim.EntityManager.GetBuffer<KnownSkill>(character).AsNativeArray().Select(known => known.SkillId).ToArray();
        }

        private int Books(SimTestWorld sim, Entity owner)
        {
            return sim.EntityManager.GetBuffer<InventorySlot>(owner).AsNativeArray().Where(slot => slot.ItemId == new ContentId("rare_spellbook")).Sum(slot => slot.Count);
        }

        private void SetHealth(SimTestWorld sim, Entity unit, int health)
        {
            sim.EntityManager.SetHealth(unit, health);
        }

        private int Health(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.HealthOf(unit);
        }

        private StatBlock Stats(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.StatsInPoints(unit);
        }

        private StatModifier[] Modifiers(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetBuffer<StatModifier>(unit).AsNativeArray().ToArray();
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
