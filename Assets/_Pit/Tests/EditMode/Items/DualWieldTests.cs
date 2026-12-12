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
            Assert.That(Stats(sim, hero).Attack, Is.EqualTo(18));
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
            Assert.That(Stats(sim, hero).Attack, Is.EqualTo(21));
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
            return sim.EntityManager.GetComponentData<FinalStats>(unit).Value;
        }
    }
}
