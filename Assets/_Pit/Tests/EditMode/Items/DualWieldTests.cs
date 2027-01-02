using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Items
{
    /// <summary>A one-handed weapon goes into the off hand only for a character that knows a skill with AllowsDualWield.</summary>
    public sealed class DualWieldTests
    {
        private const int MainHand = 0;
        private const int OffHand = 1;

        [Test]
        public void OneHandedIntoOffHand_WithoutDualWield_Refused_NothingChanges()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "rusty_sword", MainHand);
            sim.Put(sim.InventoryOf(hero), 0, "iron_sword", 1);
            sim.Tick();

            sim.MoveItem(sim.InventoryOf(hero), 0, sim.EquipmentOf(hero), OffHand);

            Assert.That(RejectionReason(sim), Is.EqualTo(ItemRefusals.OffHandWeapon));
            AssertSlot(sim, sim.EquipmentOf(hero), MainHand, "rusty_sword");
            Assert.That(Get(sim, sim.EquipmentOf(hero), OffHand).IsEmpty, Is.True);
            AssertSlot(sim, sim.InventoryOf(hero), 0, "iron_sword");
            Assert.That(Stats(sim, hero).Attack, Is.EqualTo(15));
        }

        /// <summary>Refused before the first write, also when the shield worn there would swap into the bag's slot.</summary>
        [Test]
        public void OneHandedIntoOffHand_WithoutDualWield_VersionsUnchanged([Values] bool isShieldWorn)
        {
            using var sim = new SimTestWorld(ticks: 1);
            var hero = sim.Hire("a", "warrior");
            if (isShieldWorn)
            {
                sim.Equip(hero, "wooden_shield", OffHand);
            }

            sim.Put(sim.InventoryOf(hero), 0, "iron_sword", 1);
            sim.Queue(new MoveItemRequest { From = sim.InventoryOf(hero), FromSlot = 0, ItemId = new ContentId("iron_sword"), To = sim.EquipmentOf(hero), ToSlot = OffHand });
            uint bag = sim.ChangeVersionOf<InventorySlot>(hero);
            uint worn = sim.ChangeVersionOf<EquipmentSlot>(hero);

            sim.Tick();

            Assert.That(RejectionReason(sim), Is.EqualTo(ItemRefusals.OffHandWeapon));
            Assert.That(sim.ChangeVersionOf<InventorySlot>(hero), Is.EqualTo(bag), "the bag");
            Assert.That(sim.ChangeVersionOf<EquipmentSlot>(hero), Is.EqualTo(worn), "the equipment");
        }

        /// <summary>The shield has no slot to go to among the worn items, which is said before the missing skill.</summary>
        [Test]
        public void MainHandWeaponOntoShield_WithoutDualWield_NoRoomReason()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "rusty_sword", MainHand);
            sim.Equip(hero, "wooden_shield", OffHand);

            sim.MoveItem(sim.EquipmentOf(hero), MainHand, sim.EquipmentOf(hero), OffHand);

            Assert.That(RejectionReason(sim), Is.EqualTo("No room for the replaced items."));
            AssertSlot(sim, sim.EquipmentOf(hero), MainHand, "rusty_sword");
            AssertSlot(sim, sim.EquipmentOf(hero), OffHand, "wooden_shield");
        }

        [Test]
        public void OneHandedIntoOffHand_WithDualWield_Equipped()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            Know(sim, hero, "dual_wield");
            sim.Equip(hero, "rusty_sword", MainHand);
            sim.Put(sim.InventoryOf(hero), 0, "iron_sword", 1);

            sim.MoveItem(sim.InventoryOf(hero), 0, sim.EquipmentOf(hero), OffHand);

            Assert.That(Rejections(sim), Is.EqualTo(0));
            AssertSlot(sim, sim.EquipmentOf(hero), MainHand, "rusty_sword");
            AssertSlot(sim, sim.EquipmentOf(hero), OffHand, "iron_sword");
            Assert.That(Get(sim, sim.InventoryOf(hero), 0).IsEmpty, Is.True);
        }

        /// <summary>A right click (no slot named) never picks the off hand for it: the main hand's weapon is swapped out.</summary>
        [Test]
        public void RightClickOneHanded_MainHandFull_WithoutDualWield_SwapsMainHand()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "rusty_sword", MainHand);
            sim.Put(sim.InventoryOf(hero), 3, "iron_sword", 1);

            sim.MoveItem(sim.InventoryOf(hero), 3, sim.EquipmentOf(hero), -1);

            Assert.That(Rejections(sim), Is.EqualTo(0));
            AssertSlot(sim, sim.EquipmentOf(hero), MainHand, "iron_sword");
            Assert.That(Get(sim, sim.EquipmentOf(hero), OffHand).IsEmpty, Is.True);
            AssertSlot(sim, sim.InventoryOf(hero), 3, "rusty_sword");
            Assert.That(Stats(sim, hero).Attack, Is.EqualTo(18));
        }

        [Test]
        public void RightClickOneHanded_MainHandFull_WithDualWield_GoesToOffHand()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            Know(sim, hero, "dual_wield");
            sim.Put(sim.InventoryOf(hero), 0, "rusty_sword", 1);
            sim.Put(sim.InventoryOf(hero), 1, "rusty_sword", 1);

            sim.MoveItem(sim.InventoryOf(hero), 0, sim.EquipmentOf(hero), -1);
            sim.MoveItem(sim.InventoryOf(hero), 1, sim.EquipmentOf(hero), -1);

            AssertSlot(sim, sim.EquipmentOf(hero), MainHand, "rusty_sword");
            AssertSlot(sim, sim.EquipmentOf(hero), OffHand, "rusty_sword");
            Assert.That(sim.EntityManager.GetComponentData<FinalStats>(hero).Value.Attack, Is.EqualTo(2250), "(15 + 20% of 15) × 125%, in hundredths");
        }

        [Test]
        public void ShieldIntoOffHand_WithoutDualWield_StillEquipped()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "rusty_sword", MainHand);
            sim.Put(sim.InventoryOf(hero), 0, "wooden_shield", 1);
            sim.Put(sim.InventoryOf(hero), 1, "wooden_shield", 1);

            sim.MoveItem(sim.InventoryOf(hero), 0, sim.EquipmentOf(hero), OffHand);
            Assert.That(Rejections(sim), Is.EqualTo(0), "into the off hand");
            AssertSlot(sim, sim.EquipmentOf(hero), OffHand, "wooden_shield");

            sim.MoveItem(sim.InventoryOf(hero), 1, sim.EquipmentOf(hero), -1);
            Assert.That(Rejections(sim), Is.EqualTo(0), "by a right click");
            AssertSlot(sim, sim.EquipmentOf(hero), OffHand, "wooden_shield");
            AssertSlot(sim, sim.InventoryOf(hero), 1, "wooden_shield");
        }

        [Test]
        public void MainHandWeaponOntoEmptyOffHand_WithoutDualWield_Refused()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "rusty_sword", MainHand);
            sim.Tick();

            sim.MoveItem(sim.EquipmentOf(hero), MainHand, sim.EquipmentOf(hero), OffHand);

            Assert.That(RejectionReason(sim), Is.EqualTo(ItemRefusals.OffHandWeapon));
            AssertSlot(sim, sim.EquipmentOf(hero), MainHand, "rusty_sword");
            Assert.That(Get(sim, sim.EquipmentOf(hero), OffHand).IsEmpty, Is.True);
        }

        [Test]
        public void OneHandedIntoOffHand_MainHandEmpty_WithoutDualWield_Refused()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Put(sim.InventoryOf(hero), 0, "rusty_sword", 1);

            sim.MoveItem(sim.InventoryOf(hero), 0, sim.EquipmentOf(hero), OffHand);

            Assert.That(RejectionReason(sim), Is.EqualTo(ItemRefusals.OffHandWeapon));
            Assert.That(Get(sim, sim.EquipmentOf(hero), OffHand).IsEmpty, Is.True);
            AssertSlot(sim, sim.InventoryOf(hero), 0, "rusty_sword");
        }

        [Test]
        public void LearnDualWield_ThenOffHandWeapon_Equipped()
        {
            var content = new TestContent().Create();
            content.Classes.Find(c => c.Key == "warrior").Learnable.Add(new LearnableSkillDefinition { Skill = "dual_wield", Level = 1 });
            using var sim = new SimTestWorld(content);
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "rusty_sword", MainHand);
            sim.Put(sim.InventoryOf(hero), 0, "iron_sword", 1);
            sim.MoveItem(sim.InventoryOf(hero), 0, sim.EquipmentOf(hero), OffHand);
            Assert.That(Rejections(sim), Is.EqualTo(1), "not learned yet");

            sim.Learn(hero, "dual_wield");
            sim.MoveItem(sim.InventoryOf(hero), 0, sim.EquipmentOf(hero), OffHand);

            Assert.That(Rejections(sim), Is.EqualTo(0));
            AssertSlot(sim, sim.EquipmentOf(hero), OffHand, "iron_sword");
            Assert.That(sim.EntityManager.GetComponentData<FinalStats>(hero).Value.Attack, Is.EqualTo(2625), "(18 + 20% of 15) × 125%, in hundredths");
        }

        /// <summary>Two right clicks of one-handed weapons in one tick, in the requests' content order (the bag's slot 0 first): without the passive the second swaps the main hand.</summary>
        [Test]
        public void TwoRightClicksSameTick_WithoutDualWield_SecondSwapsMainHand()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Put(sim.InventoryOf(hero), 0, "rusty_sword", 1);
            sim.Put(sim.InventoryOf(hero), 1, "iron_sword", 1);

            QueueRightClick(sim, hero, 1, "iron_sword");
            QueueRightClick(sim, hero, 0, "rusty_sword");
            sim.Tick();

            Assert.That(Rejections(sim), Is.EqualTo(0));
            AssertSlot(sim, sim.EquipmentOf(hero), MainHand, "iron_sword");
            Assert.That(Get(sim, sim.EquipmentOf(hero), OffHand).IsEmpty, Is.True);
            Assert.That(Get(sim, sim.InventoryOf(hero), 0).IsEmpty, Is.True);
            AssertSlot(sim, sim.InventoryOf(hero), 1, "rusty_sword");
        }

        [Test]
        public void TwoRightClicksSameTick_WithDualWield_MainHandThenOffHand()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            Know(sim, hero, "dual_wield");
            sim.Put(sim.InventoryOf(hero), 0, "rusty_sword", 1);
            sim.Put(sim.InventoryOf(hero), 1, "iron_sword", 1);

            QueueRightClick(sim, hero, 1, "iron_sword");
            QueueRightClick(sim, hero, 0, "rusty_sword");
            sim.Tick();

            Assert.That(Rejections(sim), Is.EqualTo(0));
            AssertSlot(sim, sim.EquipmentOf(hero), MainHand, "rusty_sword");
            AssertSlot(sim, sim.EquipmentOf(hero), OffHand, "iron_sword");
            Assert.That(Get(sim, sim.InventoryOf(hero), 0).IsEmpty && Get(sim, sim.InventoryOf(hero), 1).IsEmpty, Is.True);
        }

        /// <summary>Learning runs after the item commands in a tick, so a weapon dropped on the off hand in the learning's tick is refused.</summary>
        [Test]
        public void LearnDualWieldAndOffHandWeapon_SameTick_MoveRefused_SkillLearned()
        {
            var content = new TestContent().Create();
            content.Classes.Find(c => c.Key == "warrior").Learnable.Add(new LearnableSkillDefinition { Skill = "dual_wield", Level = 1 });
            using var sim = new SimTestWorld(content);
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "rusty_sword", MainHand);
            sim.Put(sim.InventoryOf(hero), 0, "iron_sword", 1);
            sim.Tick();

            sim.Queue(new LearnSkillRequest { Character = hero, SkillId = new ContentId("dual_wield") });
            sim.Queue(new MoveItemRequest { From = sim.InventoryOf(hero), FromSlot = 0, ItemId = new ContentId("iron_sword"), To = sim.EquipmentOf(hero), ToSlot = OffHand });
            sim.Tick();

            Assert.That(RejectionReason(sim), Is.EqualTo(ItemRefusals.OffHandWeapon));
            Assert.That(Get(sim, sim.EquipmentOf(hero), OffHand).IsEmpty, Is.True);
            AssertSlot(sim, sim.InventoryOf(hero), 0, "iron_sword");
            Assert.That(Knows(sim, hero, "dual_wield"), Is.True, "learned in the same tick");
        }

        /// <summary>
        /// A one-handed weapon dropped on the off hand beside a two-handed one displaces the two-handed one, so only the
        /// Dual wield rule is broken.
        /// </summary>
        [Test]
        public void OffHandWeaponBesideTwoHanded_WithoutDualWield_DualWieldReason()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "great_axe", MainHand);
            sim.Put(sim.InventoryOf(hero), 0, "iron_sword", 1);
            sim.Tick();

            sim.MoveItem(sim.InventoryOf(hero), 0, sim.EquipmentOf(hero), OffHand);

            Assert.That(RejectionReason(sim), Is.EqualTo(ItemRefusals.OffHandWeapon));
            AssertSlot(sim, sim.EquipmentOf(hero), MainHand, "great_axe");
            Assert.That(Get(sim, sim.EquipmentOf(hero), OffHand).IsEmpty, Is.True);
            AssertSlot(sim, sim.InventoryOf(hero), 0, "iron_sword");
        }

        /// <summary>
        /// A move that leaves hands breaking both rules gets the two-handed reason. No move makes such hands (a weapon put
        /// into the off hand displaces a two-handed one), so they are set up directly, and a helmet's move checks them.
        /// </summary>
        [Test]
        public void MoveLeavingHandsBreakingBothRules_TwoHandedReasonWins()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "great_axe", MainHand);
            sim.Equip(hero, "iron_sword", OffHand);
            sim.Put(sim.InventoryOf(hero), 0, "iron_helmet", 1);
            sim.Tick();

            sim.MoveItem(sim.InventoryOf(hero), 0, sim.EquipmentOf(hero), -1);

            Assert.That(RejectionReason(sim), Is.EqualTo("A two-handed weapon needs a free off hand."));
            AssertSlot(sim, sim.InventoryOf(hero), 0, "iron_helmet");
        }

        /// <summary>Only a known skill with the flag allows it, wherever it stands among them; one missing from content gives nothing.</summary>
        [Test]
        public void RightsOf_OnlyFlaggedSkillDualWields()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            Assert.That(RightsOf(sim, hero).DualWield, Is.False, "battle_cry");

            Know(sim, hero, "no_such_skill");
            Know(sim, hero, "toughness");
            Assert.That(RightsOf(sim, hero).DualWield, Is.False);

            Know(sim, hero, "dual_wield");
            Know(sim, hero, "pack_mule");
            Assert.That((RightsOf(sim, hero).DualWield, RightsOf(sim, hero).ShieldBeside), Is.EqualTo((true, WeaponType.None)));
        }

        private void QueueRightClick(SimTestWorld sim, Entity character, int bagSlot, string itemKey)
        {
            sim.Queue(new MoveItemRequest { From = sim.InventoryOf(character), FromSlot = bagSlot, ItemId = new ContentId(itemKey), To = sim.EquipmentOf(character), ToSlot = -1 });
        }

        private HandRights RightsOf(SimTestWorld sim, Entity character)
        {
            return default(EquipmentFit).RightsOf(ref sim.GetSingleton<ContentDatabase>().Blob.Value, sim.EntityManager.GetBuffer<KnownSkill>(character, true));
        }

        private bool Knows(SimTestWorld sim, Entity character, string skillKey)
        {
            foreach (var known in sim.EntityManager.GetBuffer<KnownSkill>(character))
            {
                if (known.SkillId == new ContentId(skillKey))
                {
                    return true;
                }
            }

            return false;
        }

        private void Know(SimTestWorld sim, Entity character, string skillKey)
        {
            sim.EntityManager.GetBuffer<KnownSkill>(character).Add(new KnownSkill { SkillId = new ContentId(skillKey) });
        }

        private ItemStack Get(SimTestWorld sim, ItemContainerRef container, int slot)
        {
            return sim.CreateItemContainers().Get(container, slot);
        }

        private void AssertSlot(SimTestWorld sim, ItemContainerRef container, int slot, string itemKey)
        {
            var stack = Get(sim, container, slot);
            Assert.That(stack.ItemId, Is.EqualTo(new ContentId(itemKey)), $"item in slot {slot}");
            Assert.That(stack.Count, Is.EqualTo(1), $"count in slot {slot}");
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

        private StatBlock Stats(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.StatsInPoints(unit);
        }
    }
}
