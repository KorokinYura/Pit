using System;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Stats;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Items
{
    public sealed class EnhancementTests
    {
        private const int MainHand = 0;
        private const int Helmet = 2;

        /// <summary>A seed whose next rolls are well above the 1 permille chance failure tests use.</summary>
        private const uint FailingSeed = 0x9E3779B9;

        [Test]
        public void Rules_ChanceByLevel()
        {
            var rules = new TestConfig().CreateEnhancementRules();
            var expected = new[] { 1000, 1000, 1000, 1000, 600, 600, 400, 400, 100, 100, 0 };
            for (int level = 0; level < expected.Length; level++)
            {
                Assert.That(rules.CalculateSuccessChancePermille(level), Is.EqualTo(expected[level]), $"level {level}");
            }
        }

        [Test]
        public void ScrollCategoryOf_WeaponsArmorAndJewelry()
        {
            var fit = default(EquipmentFit);
            Assert.That(fit.ScrollCategoryOf(EquipmentType.TwoHandedWeapon), Is.EqualTo(ScrollCategory.Weapon));
            Assert.That(fit.ScrollCategoryOf(EquipmentType.Shield), Is.EqualTo(ScrollCategory.Armor));
            Assert.That(fit.ScrollCategoryOf(EquipmentType.Boots), Is.EqualTo(ScrollCategory.Armor));
            Assert.That(fit.ScrollCategoryOf(EquipmentType.Ring), Is.EqualTo(ScrollCategory.None));
        }

        [Test]
        public void Enhance_FreshItem_CreatesInstanceAtLevelOne()
        {
            using var sim = StashWith("iron_sword", 1, "weapon_scroll", 2);

            sim.Enhance(Stash(sim), 0, Stash(sim), 1);

            Assert.That(sim.CountEntitiesWith<ItemInstance>(), Is.EqualTo(1));
            var instance = Get(sim, Stash(sim), 0).Instance;
            Assert.That(instance, Is.Not.EqualTo(Entity.Null));
            Assert.That(sim.EntityManager.GetComponentData<ItemInstance>(instance).ItemId, Is.EqualTo(new ContentId("iron_sword")));
            Assert.That(LevelAt(sim, Stash(sim), 0), Is.EqualTo(1));
            Assert.That(sim.EntityManager.HasComponent<PendingItemInstance>(instance), Is.False);
            AssertSlot(sim, Stash(sim), 1, "weapon_scroll", 1);
            var enhanced = sim.GetSingleton<ItemEnhancedEvent>();
            Assert.That(enhanced.Outcome, Is.EqualTo(EnhanceOutcome.Succeeded));
            Assert.That(enhanced.Level, Is.EqualTo(1));
        }

        [Test]
        public void Enhance_Equipped_RaisesAttack()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "iron_sword", MainHand);
            sim.Give(hero, "weapon_scroll", 2);

            sim.Enhance(sim.EquipmentOf(hero), MainHand, sim.InventoryOf(hero), 0);
            sim.Enhance(sim.EquipmentOf(hero), MainHand, sim.InventoryOf(hero), 0);

            Assert.That(LevelAt(sim, sim.EquipmentOf(hero), MainHand), Is.EqualTo(2));
            Assert.That(Stats(sim, hero).Attack, Is.EqualTo(18 + 2));
            Assert.That(Get(sim, sim.InventoryOf(hero), 0).IsEmpty, Is.True, "both scrolls used");
        }

        /// <summary>The one rule of what upgrades add: the tooltip's and the character's stats agree.</summary>
        [Test]
        public void EnhancedModifier_SameAsPermanentStats()
        {
            var gain = default(EnhancementGain);
            var enhanced = gain.CalculateEnhancedModifier(new StatModifier { Stat = StatType.Defense, Flat = 2, Percent = -3 }, 4);
            Assert.That((enhanced.Stat, enhanced.Flat, enhanced.Percent), Is.EqualTo((StatType.Defense, 8, -12)));

            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "iron_sword", MainHand);
            sim.Tick();
            int plain = Stats(sim, hero).Attack;
            sim.Give(hero, "weapon_scroll", 3);
            for (int level = 1; level <= 3; level++)
            {
                sim.Enhance(sim.EquipmentOf(hero), MainHand, sim.InventoryOf(hero), 0);
                Assert.That(LevelAt(sim, sim.EquipmentOf(hero), MainHand), Is.EqualTo(level), "precondition");
                ref var content = ref sim.GetSingleton<ContentDatabase>().Blob.Value;
                ref var modifiers = ref content.Items[content.FindItem(new ContentId("iron_sword"))].EnhancementModifiers;
                Assert.That(modifiers.Length, Is.EqualTo(1), "precondition");

                Assert.That(Stats(sim, hero).Attack, Is.EqualTo(plain + gain.CalculateEnhancedModifier(modifiers[0], level).Flat));
            }
        }

        [Test]
        public void Enhance_SafeLevels_NeverFail()
        {
            for (uint seed = 1; seed <= 20; seed++)
            {
                using var sim = StashWith("iron_sword", 1, "weapon_scroll", 4, seed);
                for (int attempt = 0; attempt < 4; attempt++)
                {
                    sim.Enhance(Stash(sim), 0, Stash(sim), 1);
                }

                Assert.That(LevelAt(sim, Stash(sim), 0), Is.EqualTo(4), $"seed {seed}");
            }
        }

        [Test]
        public void Enhance_WrongScrollCategory_Rejected()
        {
            using var sim = StashWith("iron_sword", 1, "armor_scroll", 1);

            sim.Enhance(Stash(sim), 0, Stash(sim), 1);

            Assert.That(RejectionReason(sim), Is.EqualTo("This scroll can't enhance this item."));
            AssertSlot(sim, Stash(sim), 1, "armor_scroll", 1);
            Assert.That(sim.CountEntitiesWith<ItemInstance>(), Is.EqualTo(0));
        }

        [Test]
        public void Enhance_ArmorScroll_OnHelmet()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "iron_helmet", Helmet);
            sim.Give(hero, "armor_scroll", 1);

            sim.Enhance(sim.EquipmentOf(hero), Helmet, sim.InventoryOf(hero), 0);

            Assert.That(LevelAt(sim, sim.EquipmentOf(hero), Helmet), Is.EqualTo(1));
            Assert.That(Stats(sim, hero).Defense, Is.EqualTo(303));
            Assert.That(Stats(sim, hero).MaxHp, Is.EqualTo(105));
        }

        [Test]
        public void Enhance_StartingRankOrJewelry_Rejected()
        {
            using var sim = StashWith("rusty_sword", 1, "weapon_scroll", 1);
            sim.Give(sim.Stash, "copper_ring", 1);

            sim.Enhance(Stash(sim), 0, Stash(sim), 1);
            Assert.That(RejectionReason(sim), Is.EqualTo("This item can't be enhanced."), "rusty_sword");
            sim.Enhance(Stash(sim), 2, Stash(sim), 1);
            Assert.That(RejectionReason(sim), Is.EqualTo("This item can't be enhanced."), "copper_ring");

            AssertSlot(sim, Stash(sim), 1, "weapon_scroll", 1);
        }

        [Test]
        public void Enhance_ScrollOfOtherRank_Rejected()
        {
            var content = new TestContent().Create();
            content.Items.Add(new ItemDefinition { Key = "weapon_scroll_2", Kind = ItemKind.Scroll, MaxStack = 99, Rank = 2, ScrollCategory = ScrollCategory.Weapon, Price = 900 });
            using var sim = new SimTestWorld(content);
            sim.Tick();
            sim.Give(sim.Stash, "iron_sword", 1);
            sim.Give(sim.Stash, "weapon_scroll_2", 1);

            sim.Enhance(Stash(sim), 0, Stash(sim), 1);

            Assert.That(RejectionReason(sim), Is.EqualTo("This scroll can't enhance this item."));
            AssertSlot(sim, Stash(sim), 1, "weapon_scroll_2", 1);
        }

        [Test]
        public void Enhance_AtItemMax_Rejected()
        {
            using var sim = new SimTestWorld();
            sim.Tick();
            var instance = CreateInstance(sim, "iron_helmet", 5);
            sim.Put(Stash(sim), 0, "iron_helmet", 1, instance: instance);
            sim.Give(sim.Stash, "armor_scroll", 1);

            sim.Enhance(Stash(sim), 0, Stash(sim), 1);

            Assert.That(RejectionReason(sim), Is.EqualTo("The item is at its maximum level."));
            AssertSlot(sim, Stash(sim), 1, "armor_scroll", 1);
            Assert.That(LevelAt(sim, Stash(sim), 0), Is.EqualTo(5));
        }

        [Test]
        public void Break_WornItem_CrystalsIntoWearersBag()
        {
            using var sim = new SimTestWorld(seed: FailingSeed);
            sim.SetSingleton(Rules(1000, 1));
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "iron_sword", MainHand);
            sim.Give(hero, "weapon_scroll", 2);
            sim.Enhance(sim.EquipmentOf(hero), MainHand, sim.InventoryOf(hero), 0);
            Assert.That(LevelAt(sim, sim.EquipmentOf(hero), MainHand), Is.EqualTo(1));

            sim.Enhance(sim.EquipmentOf(hero), MainHand, sim.InventoryOf(hero), 0);

            Assert.That(Get(sim, sim.EquipmentOf(hero), MainHand).IsEmpty, Is.True);
            Assert.That(sim.CountEntitiesWith<ItemInstance>(), Is.EqualTo(0));
            AssertSlot(sim, sim.InventoryOf(hero), 0, "crystal", 3);
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash).Length, Is.EqualTo(0), "nothing in the stash");
            Assert.That(Stats(sim, hero).Attack, Is.EqualTo(12));
            var enhanced = sim.GetSingleton<ItemEnhancedEvent>();
            Assert.That(enhanced.Outcome, Is.EqualTo(EnhanceOutcome.Destroyed));
            Assert.That(enhanced.ItemId, Is.EqualTo(new ContentId("iron_sword")));
            Assert.That((enhanced.BagCrystalCount, enhanced.StashCrystalCount), Is.EqualTo((3, 0)));
        }

        /// <summary>A broken bag item frees its own slot first, so the crystals land there.</summary>
        [Test]
        public void Break_CharactersBagItem_CrystalsIntoItsBag()
        {
            using var sim = new SimTestWorld(seed: FailingSeed);
            sim.SetSingleton(Rules(1));
            var hero = sim.Hire("a", "warrior");
            sim.Give(hero, "weapon_scroll", 2);
            sim.Give(hero, "iron_sword", 1);
            sim.Give(hero, "leather_cap", 18);

            sim.Enhance(sim.InventoryOf(hero), 1, sim.InventoryOf(hero), 0);

            AssertSlot(sim, sim.InventoryOf(hero), 1, "crystal", 3);
            AssertSlot(sim, sim.InventoryOf(hero), 0, "weapon_scroll", 1);
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash).Length, Is.EqualTo(0));
            var enhanced = sim.GetSingleton<ItemEnhancedEvent>();
            Assert.That((enhanced.BagCrystalCount, enhanced.StashCrystalCount), Is.EqualTo((3, 0)));
        }

        [Test]
        public void Break_WornItem_BagFull_CrystalsStackOnExisting_RestToStash()
        {
            using var sim = new SimTestWorld(seed: FailingSeed);
            sim.SetSingleton(Rules(1));
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "iron_sword", MainHand);
            sim.Give(hero, "weapon_scroll", 2);
            sim.Put(sim.InventoryOf(hero), 1, "crystal", 998);
            sim.Give(hero, "leather_cap", 18);

            sim.Enhance(sim.EquipmentOf(hero), MainHand, sim.InventoryOf(hero), 0);

            AssertSlot(sim, sim.InventoryOf(hero), 1, "crystal", 999);
            AssertSlot(sim, Stash(sim), 0, "crystal", 2);
            var enhanced = sim.GetSingleton<ItemEnhancedEvent>();
            Assert.That((enhanced.BagCrystalCount, enhanced.StashCrystalCount), Is.EqualTo((1, 2)));
        }

        [Test]
        public void Break_WornItem_BagFullNoCrystalStack_AllToStash_EventSaysSo()
        {
            using var sim = new SimTestWorld(seed: FailingSeed);
            sim.SetSingleton(Rules(1));
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "iron_sword", MainHand);
            sim.Give(hero, "weapon_scroll", 2);
            sim.Give(hero, "leather_cap", 19);

            sim.Enhance(sim.EquipmentOf(hero), MainHand, sim.InventoryOf(hero), 0);

            Assert.That(Get(sim, sim.EquipmentOf(hero), MainHand).IsEmpty, Is.True);
            AssertSlot(sim, sim.InventoryOf(hero), 0, "weapon_scroll", 1);
            AssertSlot(sim, Stash(sim), 0, "crystal", 3);
            var enhanced = sim.GetSingleton<ItemEnhancedEvent>();
            Assert.That(enhanced.Outcome, Is.EqualTo(EnhanceOutcome.Destroyed));
            Assert.That((enhanced.BagCrystalCount, enhanced.StashCrystalCount), Is.EqualTo((0, 3)));
        }

        [Test]
        public void Break_StashItem_CrystalsToStash()
        {
            using var sim = StashWith("iron_sword", 1, "weapon_scroll", 2, FailingSeed);
            sim.SetSingleton(Rules(1));
            var hero = sim.Hire("a", "warrior");

            sim.Enhance(Stash(sim), 0, Stash(sim), 1);

            AssertSlot(sim, Stash(sim), 0, "crystal", 3);
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(hero).AsNativeArray().ToArray().All(slot => slot.IsEmpty), Is.True, "no character's bag");
            var enhanced = sim.GetSingleton<ItemEnhancedEvent>();
            Assert.That((enhanced.BagCrystalCount, enhanced.StashCrystalCount), Is.EqualTo((0, 3)));
        }

        [Test]
        public void NormalScroll_TwoHandedFailure_FreesHands()
        {
            using var sim = new SimTestWorld(seed: FailingSeed);
            sim.SetSingleton(Rules(1));
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "great_axe", MainHand);
            sim.Give(hero, "weapon_scroll", 1);

            sim.Enhance(sim.EquipmentOf(hero), MainHand, sim.InventoryOf(hero), 0);

            Assert.That(Get(sim, sim.EquipmentOf(hero), MainHand).IsEmpty, Is.True);
            AssertSlot(sim, sim.InventoryOf(hero), 0, "crystal", 6);
            Assert.That(Stats(sim, hero).Attack, Is.EqualTo(12));
        }

        [Test]
        public void NormalScroll_CheapItemFailure_NoCrystals()
        {
            var content = new TestContent().Create();
            content.Items.Find(item => item.Key == "iron_sword").Price = 499;
            using var sim = new SimTestWorld(content, FailingSeed);
            sim.SetSingleton(Rules(1));
            sim.Tick();
            sim.Give(sim.Stash, "iron_sword", 1);
            sim.Give(sim.Stash, "weapon_scroll", 1);

            sim.Enhance(Stash(sim), 0, Stash(sim), 1);

            Assert.That(sim.GetSingleton<ItemEnhancedEvent>().Outcome, Is.EqualTo(EnhanceOutcome.Destroyed));
            Assert.That(sim.GetSingleton<ItemEnhancedEvent>().BagCrystalCount, Is.EqualTo(0));
            Assert.That(sim.GetSingleton<ItemEnhancedEvent>().StashCrystalCount, Is.EqualTo(0));
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash).Length, Is.EqualTo(0));
        }

        [Test]
        public void Enhance_ZeroChance_RejectedNothingUsed()
        {
            using var sim = StashWith("iron_sword", 1, "weapon_scroll", 1);
            sim.SetSingleton(Rules(0));

            sim.Enhance(Stash(sim), 0, Stash(sim), 1);

            Assert.That(RejectionReason(sim), Is.EqualTo("The item can't be enhanced further."));
            AssertSlot(sim, Stash(sim), 0, "iron_sword", 1);
            AssertSlot(sim, Stash(sim), 1, "weapon_scroll", 1);
        }

        [Test]
        public void Enhance_EmptySlot_Rejected()
        {
            using var sim = StashWith("iron_sword", 1, "weapon_scroll", 1);

            sim.Enhance(Stash(sim), 5, Stash(sim), 1);

            Assert.That(RejectionReason(sim), Is.EqualTo("No item in this slot."));
        }

        [Test]
        public void Enhance_ScrollBeforeItemInStash_ItemKeepsSlot()
        {
            using var sim = new SimTestWorld();
            sim.Tick();
            sim.Give(sim.Stash, "weapon_scroll", 1);
            sim.Give(sim.Stash, "iron_sword", 1);

            sim.Enhance(Stash(sim), 1, Stash(sim), 0);

            Assert.That(Get(sim, Stash(sim), 0).IsEmpty, Is.True);
            Assert.That(LevelAt(sim, Stash(sim), 1), Is.EqualTo(1));
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash).Length, Is.EqualTo(2));
        }

        [Test]
        public void Attach_OrphanInstances_Destroyed()
        {
            using var sim = new SimTestWorld();
            sim.Tick();
            var enhanced = CreateInstance(sim, "iron_sword", 1);
            sim.Put(Stash(sim), 0, "iron_sword", 1, instance: enhanced);
            sim.Give(sim.Stash, "leather_cap", 1);
            var onInstancedSlot = CreatePending(sim, "iron_sword", Stash(sim), 0);
            var onOtherItem = CreatePending(sim, "iron_sword", Stash(sim), 1);
            var onMissingOwner = CreatePending(sim, "iron_sword", sim.InventoryOf(Entity.Null), 0);

            sim.Tick();

            Assert.That(sim.EntityManager.Exists(onInstancedSlot), Is.False);
            Assert.That(sim.EntityManager.Exists(onOtherItem), Is.False);
            Assert.That(sim.EntityManager.Exists(onMissingOwner), Is.False);
            Assert.That(Get(sim, Stash(sim), 0).Instance, Is.EqualTo(enhanced));
            Assert.That(Get(sim, Stash(sim), 1).Instance, Is.EqualTo(Entity.Null));
        }

        [Test]
        public void NormalScroll_FreshItemFailure_Destroyed()
        {
            using var sim = StashWith("iron_sword", 1, "weapon_scroll", 1, FailingSeed);
            sim.SetSingleton(Rules(1));

            sim.Enhance(Stash(sim), 0, Stash(sim), 1);

            Assert.That(sim.CountEntitiesWith<ItemInstance>(), Is.EqualTo(0));
            AssertSlot(sim, Stash(sim), 0, "crystal", 3);
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash).Length, Is.EqualTo(1), "the used scroll's slot is trimmed");
        }

        [Test]
        public void StableScroll_Failure_KeepsItemAndLevel()
        {
            using var sim = StashWith("iron_sword", 1, "weapon_scroll", 1, FailingSeed);
            sim.SetSingleton(Rules(1000, 1));
            sim.Give(sim.Stash, "stable_weapon_scroll", 2);
            sim.Enhance(Stash(sim), 0, Stash(sim), 1);
            var instance = Get(sim, Stash(sim), 0).Instance;

            sim.Enhance(Stash(sim), 0, Stash(sim), 2);

            Assert.That(Get(sim, Stash(sim), 0).Instance, Is.EqualTo(instance));
            Assert.That(LevelAt(sim, Stash(sim), 0), Is.EqualTo(1));
            AssertSlot(sim, Stash(sim), 2, "stable_weapon_scroll", 1);
            Assert.That(sim.GetSingleton<ItemEnhancedEvent>().Outcome, Is.EqualTo(EnhanceOutcome.Failed));
        }

        [Test]
        public void Enhance_InLocation_OwnItemOwnScroll_Applied()
        {
            using var sim = new SimTestWorld();
            var hero = sim.HireInArena();
            sim.Give(hero, "iron_sword", 1);
            sim.Give(hero, "weapon_scroll", 1);

            sim.Enhance(sim.InventoryOf(hero), 0, sim.InventoryOf(hero), 1);

            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(LevelAt(sim, sim.InventoryOf(hero), 0), Is.EqualTo(1));
            Assert.That(Get(sim, sim.InventoryOf(hero), 1).IsEmpty, Is.True, "the scroll is used");
        }

        /// <summary>The stash as either container is out of reach of a character in a location.</summary>
        [Test]
        public void Enhance_InLocation_StashScroll_Refused()
        {
            using var sim = new SimTestWorld();
            var hero = sim.HireInArena();
            sim.Give(hero, "iron_sword", 1);
            sim.Give(hero, "weapon_scroll", 1);
            sim.Give(sim.Stash, "iron_sword", 1);
            sim.Give(sim.Stash, "weapon_scroll", 1);

            sim.Enhance(sim.InventoryOf(hero), 0, Stash(sim), 1);
            Assert.That(RejectionReason(sim), Is.EqualTo("The stash is only reachable in the village."), "a stash scroll");
            sim.Enhance(Stash(sim), 0, sim.InventoryOf(hero), 1);
            Assert.That(RejectionReason(sim), Is.EqualTo("The stash is only reachable in the village."), "a stash item");

            AssertSlot(sim, sim.InventoryOf(hero), 1, "weapon_scroll", 1);
            AssertSlot(sim, Stash(sim), 1, "weapon_scroll", 1);
            Assert.That(sim.CountEntitiesWith<ItemInstance>(), Is.EqualTo(0));
        }

        [Test]
        public void Enhance_ItemAndScrollOfTwoCharacters_RefusedInHubToo()
        {
            using var sim = new SimTestWorld();
            var first = sim.Hire("a", "warrior");
            var second = sim.Hire("b", "warrior");
            sim.Give(first, "iron_sword", 1);
            sim.Give(second, "weapon_scroll", 1);

            sim.Enhance(sim.InventoryOf(first), 0, sim.InventoryOf(second), 0);
            Assert.That(RejectionReason(sim), Is.EqualTo("The item and the scroll must be in one place."), "in the hub");

            sim.SendGroup(sim.CreateGroup(first, second), "arena");
            sim.Enhance(sim.InventoryOf(first), 0, sim.InventoryOf(second), 0);
            Assert.That(RejectionReason(sim), Is.EqualTo("The item and the scroll must be in one place."), "in a location");

            AssertSlot(sim, sim.InventoryOf(second), 0, "weapon_scroll", 1);
            Assert.That(sim.CountEntitiesWith<ItemInstance>(), Is.EqualTo(0));
        }

        /// <summary>In the hub the stash is within reach, but it and the character are two places, whichever holds the item.</summary>
        [Test]
        public void Enhance_OwnItemStashScroll_RefusedInHub()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Give(hero, "iron_sword", 1);
            sim.Give(hero, "weapon_scroll", 1);
            sim.Give(sim.Stash, "iron_sword", 1);
            sim.Give(sim.Stash, "weapon_scroll", 1);

            sim.Enhance(sim.InventoryOf(hero), 0, Stash(sim), 1);
            Assert.That(RejectionReason(sim), Is.EqualTo("The item and the scroll must be in one place."), "a stash scroll");
            sim.Enhance(Stash(sim), 0, sim.InventoryOf(hero), 1);
            Assert.That(RejectionReason(sim), Is.EqualTo("The item and the scroll must be in one place."), "a stash item");

            AssertSlot(sim, sim.InventoryOf(hero), 1, "weapon_scroll", 1);
            AssertSlot(sim, Stash(sim), 1, "weapon_scroll", 1);
            Assert.That(sim.CountEntitiesWith<ItemInstance>(), Is.EqualTo(0));
        }

        /// <summary>A character's equipment and inventory are one place, in a location too.</summary>
        [Test]
        public void Enhance_EquippedItemOwnBagScroll_Applied()
        {
            // No decisions: the looped battle cry would raise the attack too.
            using var sim = new SimTestWorld(decisions: false);
            var hero = sim.HireInArena();
            sim.Equip(hero, "iron_sword", MainHand);
            sim.Give(hero, "weapon_scroll", 1);

            sim.Enhance(sim.EquipmentOf(hero), MainHand, sim.InventoryOf(hero), 0);

            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(LevelAt(sim, sim.EquipmentOf(hero), MainHand), Is.EqualTo(1));
            Assert.That(Stats(sim, hero).Attack, Is.EqualTo(18 + 1));
        }

        [Test]
        public void Enhance_BothInStash_InHub_Applied()
        {
            using var sim = StashWith("iron_sword", 1, "weapon_scroll", 1);
            sim.Hire("a", "warrior");

            sim.Enhance(Stash(sim), 0, Stash(sim), 1);

            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(LevelAt(sim, Stash(sim), 0), Is.EqualTo(1));
        }

        /// <summary>A lock guards against selling, dismantling and unloading, not against use.</summary>
        [Test]
        public void Enhance_ScrollInLockedSlot_Used()
        {
            using var sim = new SimTestWorld();
            var hero = sim.HireInArena();
            sim.Give(hero, "iron_sword", 1);
            sim.Put(sim.InventoryOf(hero), 1, "weapon_scroll", 2, isLocked: true);

            sim.Enhance(sim.InventoryOf(hero), 0, sim.InventoryOf(hero), 1);

            Assert.That(LevelAt(sim, sim.InventoryOf(hero), 0), Is.EqualTo(1));
            AssertSlot(sim, sim.InventoryOf(hero), 1, "weapon_scroll", 1);
            Assert.That(Get(sim, sim.InventoryOf(hero), 1).IsLocked, Is.True);
        }

        [Test]
        public void Break_InLocation_CrystalsIntoBag()
        {
            using var sim = new SimTestWorld(seed: FailingSeed);
            sim.DisableDecisions();
            sim.SetSingleton(Rules(1));
            var hero = sim.HireInArena();
            sim.Give(hero, "iron_sword", 1);
            sim.Give(hero, "weapon_scroll", 1);

            sim.Enhance(sim.InventoryOf(hero), 0, sim.InventoryOf(hero), 1);

            Assert.That(sim.GetSingleton<ItemEnhancedEvent>().Outcome, Is.EqualTo(EnhanceOutcome.Destroyed));
            AssertSlot(sim, sim.InventoryOf(hero), 0, "crystal", 3);
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash).Length, Is.EqualTo(0));
        }

        [Test]
        public void Enhance_ScrollOfMissingContainer_Refused()
        {
            using var sim = StashWith("iron_sword", 1, "weapon_scroll", 1);

            sim.Enhance(Stash(sim), 0, sim.InventoryOf(Entity.Null), 0);

            Assert.That(RejectionReason(sim), Is.EqualTo("Item container does not exist."));
            AssertSlot(sim, Stash(sim), 0, "iron_sword", 1);
            AssertSlot(sim, Stash(sim), 1, "weapon_scroll", 1);
        }

        /// <summary>In a location the living enhance and the dead don't, with a scroll of their own or the stash's.</summary>
        [Test]
        public void Enhance_DeadMembersGear_Refused()
        {
            using var sim = new SimTestWorld();
            var dead = sim.CreateDeadMember();
            var living = sim.FindCharacter("b");
            sim.Equip(dead, "iron_sword", MainHand);
            sim.Give(dead, "weapon_scroll", 1);
            sim.Give(sim.Stash, "weapon_scroll", 1);
            sim.Equip(living, "iron_sword", MainHand);
            sim.Give(living, "weapon_scroll", 1);

            sim.Enhance(sim.EquipmentOf(dead), MainHand, sim.InventoryOf(dead), 0);
            Assert.That(RejectionReason(sim), Is.EqualTo("A dead character takes no item orders."), "its own scroll");
            sim.Enhance(sim.EquipmentOf(dead), MainHand, Stash(sim), 0);
            Assert.That(RejectionReason(sim), Is.EqualTo("A dead character takes no item orders."), "the stash's scroll");
            sim.Enhance(sim.EquipmentOf(living), MainHand, sim.InventoryOf(dead), 0);
            Assert.That(RejectionReason(sim), Is.EqualTo("A dead character takes no item orders."), "the dead one's scroll");

            AssertSlot(sim, sim.EquipmentOf(dead), MainHand, "iron_sword", 1);
            AssertSlot(sim, sim.InventoryOf(dead), 0, "weapon_scroll", 1);
            AssertSlot(sim, Stash(sim), 0, "weapon_scroll", 1);
            Assert.That(sim.CountEntitiesWith<ItemInstance>(), Is.EqualTo(0));

            sim.Enhance(sim.EquipmentOf(living), MainHand, sim.InventoryOf(living), 0);
            Assert.That(LevelAt(sim, sim.EquipmentOf(living), MainHand), Is.EqualTo(1), "the living fellow");
        }

        [Test]
        public void Enhance_SameFreshItemTwiceInOneTick_OneInstance()
        {
            using var sim = StashWith("iron_sword", 1, "weapon_scroll", 2);

            RequestEnhance(sim, Stash(sim), 0, Stash(sim), 1);
            RequestEnhance(sim, Stash(sim), 0, Stash(sim), 1);
            sim.Tick();

            Assert.That(sim.CountEntitiesWith<ItemInstance>(), Is.EqualTo(1));
            Assert.That(LevelAt(sim, Stash(sim), 0), Is.EqualTo(1));
            Assert.That(RejectionReason(sim), Is.EqualTo("This item is already being enhanced."));
            AssertSlot(sim, Stash(sim), 1, "weapon_scroll", 1);
        }

        [Test]
        public void Enhance_EnhancedItemTwiceInOneTick_TwoLevels()
        {
            using var sim = StashWith("iron_sword", 1, "weapon_scroll", 3);
            sim.Enhance(Stash(sim), 0, Stash(sim), 1);

            RequestEnhance(sim, Stash(sim), 0, Stash(sim), 1);
            RequestEnhance(sim, Stash(sim), 0, Stash(sim), 1);
            sim.Tick();

            Assert.That(LevelAt(sim, Stash(sim), 0), Is.EqualTo(3));
            Assert.That(Rejections(sim), Is.EqualTo(0));
        }

        [Test]
        public void Move_KeepsInstanceAndLevel()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Give(sim.Stash, "iron_sword", 1);
            sim.Give(sim.Stash, "weapon_scroll", 1);
            sim.Enhance(Stash(sim), 0, Stash(sim), 1);
            var instance = Get(sim, Stash(sim), 0).Instance;

            sim.MoveItem(Stash(sim), 0, sim.InventoryOf(hero), -1);
            sim.MoveItem(sim.InventoryOf(hero), 0, sim.EquipmentOf(hero), MainHand);

            Assert.That(Get(sim, sim.EquipmentOf(hero), MainHand).Instance, Is.EqualTo(instance));
            Assert.That(LevelAt(sim, sim.EquipmentOf(hero), MainHand), Is.EqualTo(1));
            Assert.That(Stats(sim, hero).Attack, Is.EqualTo(19));
        }

        [Test]
        public void Sell_KeepsInstanceForBuyback()
        {
            using var sim = StashWith("iron_sword", 1, "weapon_scroll", 1);
            sim.Enhance(Stash(sim), 0, Stash(sim), 1);
            var instance = Get(sim, Stash(sim), 0).Instance;

            sim.Sell(0, "iron_sword");

            Assert.That(sim.CountEntitiesWith<ItemInstance>(), Is.EqualTo(1));
            Assert.That(sim.BuybackList.Single().Instance, Is.EqualTo(instance));
            Assert.That(sim.Gold, Is.EqualTo(375));
        }

        [Test]
        public void Build_EnhancementOnStartingRank_Throws()
        {
            var definitions = new TestContent().Create();
            var sword = definitions.Items.Find(item => item.Key == "rusty_sword");
            sword.MaxEnhancementLevel = 5;
            sword.EnhancementModifiers.Add(new StatModifier { Stat = StatType.Attack, Flat = 1 });

            AssertBuildThrows(definitions, "rusty_sword");
        }

        [Test]
        public void Build_EnhancementWithoutModifiers_Throws()
        {
            var definitions = new TestContent().Create();
            definitions.Items.Find(item => item.Key == "iron_sword").EnhancementModifiers.Clear();

            AssertBuildThrows(definitions, "iron_sword");
        }

        [Test]
        public void Build_ScrollWithoutCategoryOrRank_Throws()
        {
            var definitions = new TestContent().Create();
            definitions.Items.Find(item => item.Key == "weapon_scroll").ScrollCategory = ScrollCategory.None;
            AssertBuildThrows(definitions, "weapon_scroll");

            definitions = new TestContent().Create();
            definitions.Items.Find(item => item.Key == "armor_scroll").Rank = 0;
            AssertBuildThrows(definitions, "armor_scroll");
        }

        [Test]
        public void Build_ScrollDataOnOtherItem_Throws()
        {
            var definitions = new TestContent().Create();
            definitions.Items.Find(item => item.Key == "rage_potion").ScrollType = ScrollType.Stable;

            AssertBuildThrows(definitions, "rage_potion");
        }

        [Test]
        public void Build_KeepsEnhancementAndScrollData()
        {
            using var blob = new ContentBlobBuilder().Build(new TestContent().Create());
            ref var sword = ref blob.Value.Items[blob.Value.FindItem(new ContentId("iron_sword"))];
            Assert.That(sword.MaxEnhancementLevel, Is.EqualTo(10));
            Assert.That(sword.EnhancementModifiers[0].Flat, Is.EqualTo(1));
            Assert.That(sword.EnhancementModifiers[0].SourceItemId, Is.EqualTo(new ContentId("iron_sword")));
            ref var scroll = ref blob.Value.Items[blob.Value.FindItem(new ContentId("stable_weapon_scroll"))];
            Assert.That(scroll.Kind, Is.EqualTo(ItemKind.Scroll));
            Assert.That(scroll.Rank, Is.EqualTo(1));
            Assert.That(scroll.ScrollCategory, Is.EqualTo(ScrollCategory.Weapon));
            Assert.That(scroll.ScrollType, Is.EqualTo(ScrollType.Stable));
        }

        /// <summary>A request naming items the slots no longer hold (refilled earlier in the tick) touches neither of them.</summary>
        [Test]
        public void Enhance_SlotHoldsAnotherItem_Rejected([Values(false, true)] bool scrollChanged)
        {
            using var sim = StashWith("iron_sword", 1, "weapon_scroll", 1);
            var request = new EnhanceItemRequest
            {
                Container = Stash(sim),
                Slot = 0,
                ItemId = new ContentId(scrollChanged ? "iron_sword" : "rusty_sword"),
                ScrollContainer = Stash(sim),
                ScrollSlot = 1,
                ScrollItemId = new ContentId(scrollChanged ? "armor_scroll" : "weapon_scroll"),
            };
            sim.EntityManager.AddComponentData(sim.EntityManager.CreateEntity(), request);

            sim.Tick();

            Assert.That(RejectionReason(sim), Is.EqualTo("The slot no longer holds that item."));
            AssertSlot(sim, Stash(sim), 0, "iron_sword", 1);
            AssertSlot(sim, Stash(sim), 1, "weapon_scroll", 1);
            Assert.That(sim.CountEntitiesWith<ItemInstance>(), Is.EqualTo(0));
        }

        /// <summary>
        /// The player drops a normal scroll on a fresh sword while a swap in the same tick moves a +2 copy of the same item
        /// into that slot: the request names the fresh copy, so the +2 one is never put at risk.
        /// </summary>
        [Test]
        public void Enhance_SameItemSwappedInThisTick_Rejected()
        {
            using var sim = StashWith("iron_sword", 1, "weapon_scroll", 1);
            var enhanced = CreateInstance(sim, "iron_sword", 2);
            sim.Put(Stash(sim), 2, "iron_sword", 1, instance: enhanced);
            RequestEnhance(sim, Stash(sim), 0, Stash(sim), 1);
            var swap = new MoveItemRequest { From = Stash(sim), FromSlot = 2, ItemId = new ContentId("iron_sword"), To = Stash(sim), ToSlot = 0 };
            sim.EntityManager.AddComponentData(sim.EntityManager.CreateEntity(), swap);

            sim.Tick();

            Assert.That(RejectionReason(sim), Is.EqualTo("The slot no longer holds that item."));
            Assert.That(Get(sim, Stash(sim), 0).Instance, Is.EqualTo(enhanced));
            Assert.That(LevelAt(sim, Stash(sim), 0), Is.EqualTo(2));
            AssertSlot(sim, Stash(sim), 1, "weapon_scroll", 1);
            Assert.That(sim.CountEntitiesWith<ItemInstance>(), Is.EqualTo(1));
        }

        /// <summary>The bag and the stash have no room: the crystals go to the stash over its capacity, in as many slots as they need.</summary>
        [TestCase(999, 1)]
        [TestCase(2, 2)]
        public void Break_WornItem_BagAndStashFull_CrystalsIntoStashOverCapacity(int crystalStack, int slots)
        {
            using var sim = WornSwordNoRoom(out var hero, crystalStack);

            sim.Enhance(sim.EquipmentOf(hero), MainHand, sim.InventoryOf(hero), 0);

            Assert.That(Rejections(sim), Is.Zero);
            var enhanced = sim.GetSingleton<ItemEnhancedEvent>();
            Assert.That((enhanced.Outcome, enhanced.BagCrystalCount, enhanced.StashCrystalCount), Is.EqualTo((EnhanceOutcome.Destroyed, 0, 3)));
            Assert.That(Get(sim, sim.EquipmentOf(hero), MainHand).IsEmpty, Is.True);
            AssertSlot(sim, sim.InventoryOf(hero), 0, "weapon_scroll", 1);
            AssertSlot(sim, Stash(sim), 0, "leather_cap", 1);
            AssertSlot(sim, Stash(sim), 1, "crystal", crystalStack == 2 ? 2 : 3);
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash).Length, Is.EqualTo(1 + slots), "over the capacity of 1 by the slots they need");
        }

        /// <summary>The bag's crystal stack takes 1 of the 3 and the stash's 1; the last takes a slot over the capacity.</summary>
        [Test]
        public void Break_WornItem_StacksTakeOnlyPart_RestIntoStashOverCapacity()
        {
            using var sim = WornSwordNoRoom(out var hero);
            sim.Put(sim.InventoryOf(hero), 1, "crystal", 998);
            sim.Put(Stash(sim), 0, "crystal", 998);

            sim.Enhance(sim.EquipmentOf(hero), MainHand, sim.InventoryOf(hero), 0);

            Assert.That(Rejections(sim), Is.Zero);
            var enhanced = sim.GetSingleton<ItemEnhancedEvent>();
            Assert.That((enhanced.BagCrystalCount, enhanced.StashCrystalCount), Is.EqualTo((1, 2)));
            AssertSlot(sim, sim.InventoryOf(hero), 1, "crystal", 999);
            AssertSlot(sim, Stash(sim), 0, "crystal", 999);
            AssertSlot(sim, Stash(sim), 1, "crystal", 1);
        }

        [Test]
        public void Break_WornItem_StacksTakeAll_CrystalsSplit()
        {
            using var sim = WornSwordNoRoom(out var hero);
            sim.Put(sim.InventoryOf(hero), 1, "crystal", 998);
            sim.Put(Stash(sim), 0, "crystal", 997);

            sim.Enhance(sim.EquipmentOf(hero), MainHand, sim.InventoryOf(hero), 0);

            Assert.That(Rejections(sim), Is.Zero);
            AssertSlot(sim, sim.InventoryOf(hero), 1, "crystal", 999);
            AssertSlot(sim, Stash(sim), 0, "crystal", 999);
        }

        [Test]
        public void Break_WornItem_NoRoomButLastScroll_CrystalsTakeItsSlot()
        {
            using var sim = WornSwordNoRoom(out var hero);
            sim.Put(sim.InventoryOf(hero), 0, "weapon_scroll", 1);

            sim.Enhance(sim.EquipmentOf(hero), MainHand, sim.InventoryOf(hero), 0);

            Assert.That(Rejections(sim), Is.Zero);
            AssertSlot(sim, sim.InventoryOf(hero), 0, "crystal", 3);
        }

        [Test]
        public void Break_BagItem_BagAndStashFull_CrystalsTakeItsSlot()
        {
            using var sim = WornSwordNoRoom(out var hero);
            sim.Put(sim.InventoryOf(hero), 1, "iron_sword", 1);

            sim.Enhance(sim.InventoryOf(hero), 1, sim.InventoryOf(hero), 0);

            Assert.That(Rejections(sim), Is.Zero);
            AssertSlot(sim, sim.InventoryOf(hero), 1, "crystal", 3);
        }

        [Test]
        public void Break_StashItem_StashOverCapacity_CrystalsTakeItsSlot()
        {
            using var sim = WornSwordNoRoom(out _);
            sim.Put(Stash(sim), 1, "iron_sword", 1);
            sim.Put(Stash(sim), 2, "weapon_scroll", 2);

            sim.Enhance(Stash(sim), 1, Stash(sim), 2);

            Assert.That(Rejections(sim), Is.Zero);
            AssertSlot(sim, Stash(sim), 0, "leather_cap", 1);
            AssertSlot(sim, Stash(sim), 1, "crystal", 3);
            AssertSlot(sim, Stash(sim), 2, "weapon_scroll", 1);
        }

        /// <summary>A stash item's crystals need more slots than it leaves.</summary>
        [Test]
        public void Break_StashItem_StashFull_CrystalsGoOverCapacity()
        {
            using var sim = WornSwordNoRoom(out _, crystalStack: 1);
            sim.Put(Stash(sim), 0, "iron_sword", 1);
            sim.Put(Stash(sim), 1, "weapon_scroll", 2);

            sim.Enhance(Stash(sim), 0, Stash(sim), 1);

            Assert.That(Rejections(sim), Is.Zero);
            Assert.That(sim.GetSingleton<ItemEnhancedEvent>().StashCrystalCount, Is.EqualTo(3));
            AssertSlot(sim, Stash(sim), 0, "crystal", 1);
            AssertSlot(sim, Stash(sim), 1, "weapon_scroll", 1);
            AssertSlot(sim, Stash(sim), 2, "crystal", 1);
            AssertSlot(sim, Stash(sim), 3, "crystal", 1);
        }

        /// <summary>The first character's crystals take the stash's last slot, the second's go over its capacity.</summary>
        [Test]
        public void TwoBreaksSameTick_FirstTakesLastRoom_SecondGoesOverCapacity()
        {
            var content = new TestContent().Create();
            content.Items.Find(item => item.Key == "crystal").MaxStack = 3;
            using var sim = new SimTestWorld(content, FailingSeed, ticks: 1, stashCapacity: 1);
            sim.SetSingleton(Rules(1));
            var heroes = new[] { sim.Hire("a", "warrior"), sim.Hire("b", "warrior") };
            foreach (var hero in heroes)
            {
                sim.Equip(hero, "iron_sword", MainHand);
                sim.Give(hero, "weapon_scroll", 2);
                sim.Give(hero, "leather_cap", sim.EntityManager.GetBuffer<InventorySlot>(hero).Length - 1);
                RequestEnhance(sim, sim.EquipmentOf(hero), MainHand, sim.InventoryOf(hero), 0);
            }

            sim.Tick();

            Assert.That(Rejections(sim), Is.Zero);
            AssertSlot(sim, Stash(sim), 0, "crystal", 3);
            AssertSlot(sim, Stash(sim), 1, "crystal", 3);
            foreach (var hero in heroes)
            {
                Assert.That(Get(sim, sim.EquipmentOf(hero), MainHand).IsEmpty, Is.True);
            }
        }

        /// <summary>The crystals of a broken worn item all find room in the bag; a success makes none.</summary>
        [Test]
        public void CharactersItem_NothingIntoStash_StashChangeVersionUnchanged([Values(1, 1000)] int chance)
        {
            using var sim = WornSwordNoRoom(out var hero);
            sim.SetSingleton(Rules(chance));
            sim.Put(sim.InventoryOf(hero), 0, "weapon_scroll", 1);
            RequestEnhance(sim, sim.EquipmentOf(hero), MainHand, sim.InventoryOf(hero), 0);
            uint version = sim.ChangeVersionOf<InventorySlot>(sim.Stash);

            sim.Tick();

            var enhanced = sim.GetSingleton<ItemEnhancedEvent>();
            Assert.That((enhanced.Outcome, enhanced.StashCrystalCount), Is.EqualTo((chance == 1 ? EnhanceOutcome.Destroyed : EnhanceOutcome.Succeeded, 0)));
            Assert.That(sim.ChangeVersionOf<InventorySlot>(sim.Stash), Is.EqualTo(version));
        }

        [Test]
        public void RefusedStashItem_StashChangeVersionUnchanged()
        {
            using var sim = StashWith("iron_sword", 1, "armor_scroll", 2, FailingSeed);
            RequestEnhance(sim, Stash(sim), 0, Stash(sim), 1);
            // Read after the request is made: the test world's own read of the slots writes.
            uint version = sim.ChangeVersionOf<InventorySlot>(sim.Stash);

            sim.Tick();

            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { ItemRefusals.WrongScroll }));
            Assert.That(sim.ChangeVersionOf<InventorySlot>(sim.Stash), Is.EqualTo(version));
        }

        /// <summary>A character wearing an iron_sword (3 crystals) that will break, its bag full (2 scrolls, then caps), and a full stash of one cap.</summary>
        private SimTestWorld WornSwordNoRoom(out Entity hero, int crystalStack = 999)
        {
            var content = new TestContent().Create();
            content.Items.Find(item => item.Key == "crystal").MaxStack = crystalStack;
            var sim = new SimTestWorld(content, FailingSeed, ticks: 1, stashCapacity: 1);
            try
            {
                sim.SetSingleton(Rules(1));
                hero = sim.Hire("a", "warrior");
                sim.Equip(hero, "iron_sword", MainHand);
                sim.Give(hero, "weapon_scroll", 2);
                sim.Give(hero, "leather_cap", sim.EntityManager.GetBuffer<InventorySlot>(hero).Length - 1);
                sim.Put(Stash(sim), 0, "leather_cap", 1);
            }
            catch
            {
                sim.Dispose();
                throw;
            }

            return sim;
        }

        /// <summary>A world after its first tick whose stash holds the item in slot 0 and the scrolls in slot 1.</summary>
        private SimTestWorld StashWith(string itemKey, int itemCount, string scrollKey, int scrollCount, uint seed = 1)
        {
            var sim = new SimTestWorld(seed: seed, ticks: 1);
            try
            {
                sim.Give(sim.Stash, itemKey, itemCount);
                sim.Give(sim.Stash, scrollKey, scrollCount);
            }
            catch
            {
                sim.Dispose();
                throw;
            }

            return sim;
        }

        private EnhancementRules Rules(params int[] chances)
        {
            var rules = new EnhancementRules();
            foreach (var chance in chances)
            {
                rules.SuccessChancePermille.Add(chance);
            }

            return rules;
        }

        private Entity CreateInstance(SimTestWorld sim, string itemKey, int level)
        {
            var instance = sim.EntityManager.CreateEntity();
            sim.EntityManager.AddComponentData(instance, new ItemInstance { ItemId = new ContentId(itemKey) });
            sim.EntityManager.AddComponentData(instance, new Enhancement { Level = level });
            return instance;
        }

        private Entity CreatePending(SimTestWorld sim, string itemKey, ItemContainerRef container, int slot)
        {
            var instance = CreateInstance(sim, itemKey, 1);
            sim.EntityManager.AddComponentData(instance, new PendingItemInstance { Container = container, Slot = slot });
            return instance;
        }

        private void RequestEnhance(SimTestWorld sim, ItemContainerRef container, int slot, ItemContainerRef scrollContainer, int scrollSlot)
        {
            var request = new EnhanceItemRequest { Container = container, Slot = slot, ItemId = sim.SeenItem(container, slot), Instance = sim.SeenStack(container, slot).Instance, ScrollContainer = scrollContainer, ScrollSlot = scrollSlot, ScrollItemId = sim.SeenItem(scrollContainer, scrollSlot) };
            sim.EntityManager.AddComponentData(sim.EntityManager.CreateEntity(), request);
        }

        private ItemContainerRef Stash(SimTestWorld sim)
        {
            return sim.InventoryOf(sim.Stash);
        }

        private ItemStack Get(SimTestWorld sim, ItemContainerRef container, int slot)
        {
            return sim.CreateItemContainers().Get(container, slot);
        }

        private int LevelAt(SimTestWorld sim, ItemContainerRef container, int slot)
        {
            var instance = Get(sim, container, slot).Instance;
            return instance == Entity.Null ? 0 : sim.EntityManager.GetComponentData<Enhancement>(instance).Level;
        }

        private void AssertSlot(SimTestWorld sim, ItemContainerRef container, int slot, string itemKey, int count)
        {
            var stack = Get(sim, container, slot);
            Assert.That(stack.ItemId, Is.EqualTo(new ContentId(itemKey)), $"item in slot {slot}");
            Assert.That(stack.Count, Is.EqualTo(count), $"count in slot {slot}");
        }

        private void AssertBuildThrows(ContentDefinitions definitions, string key)
        {
            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains(key));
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
