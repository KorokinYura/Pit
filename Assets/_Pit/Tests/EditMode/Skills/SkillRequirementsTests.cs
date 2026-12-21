using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Skills;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Skills
{
    /// <summary>
    /// What a character holds and wears against what a skill needs (Yura, 2026-12-20/21): any of the skill's weapon types in
    /// either hand, and any of its armor types on the body piece.
    /// </summary>
    public sealed class SkillRequirementsTests
    {
        /// <summary>An active skill that needs a one-handed or a two-handed sword.</summary>
        private const string SwordSkill = "sword_cut";
        /// <summary>A passive that needs heavy armor.</summary>
        private const string HeavyPassive = "heavy_guard";
        /// <summary>A passive that needs a shield and light armor.</summary>
        private const string ShieldPassive = "shield_wall";
        private const string HeavyArmor = "iron_armor";

        [Test]
        public void AreMet_NoRequirement_True()
        {
            using var sim = new SimTestWorld(Content());
            var bare = sim.Hire("bare", "warrior");
            var geared = sim.Hire("geared", "warrior");
            sim.Equip(geared, "great_axe", Slot(EquipmentSlotKind.MainHand));
            sim.Equip(geared, "cloth_armor", Slot(EquipmentSlotKind.Armor));

            Assert.That(AreMet(sim, bare, "slash"), Is.True, "nothing held or worn");
            Assert.That(AreMet(sim, geared, "slash"), Is.True, "an axe and a robe");
            Assert.That(Gear(sim, bare), Is.EqualTo(default(GearTypes)), "empty hands and no armor");
        }

        /// <summary>Either hand counts, so a character with two different weapons may use both types' skills.</summary>
        [Test]
        public void AreMet_WeaponInEitherHand_True()
        {
            using var sim = new SimTestWorld(Content());
            var offHand = sim.Hire("off", "warrior");
            sim.Equip(offHand, "rusty_sword", Slot(EquipmentSlotKind.OffHand));
            var both = sim.Hire("both", "warrior");
            sim.Equip(both, "rusty_sword", Slot(EquipmentSlotKind.MainHand));
            sim.Equip(both, "wooden_shield", Slot(EquipmentSlotKind.OffHand));

            Assert.That(Gear(sim, offHand).Held, Is.EqualTo(WeaponType.OneHandedSword));
            Assert.That(AreMet(sim, offHand, SwordSkill), Is.True, "a sword in the off hand");
            Assert.That(Gear(sim, both).Held, Is.EqualTo(WeaponType.OneHandedSword | WeaponType.Shield), "both hands' types");
            Assert.That(AreMet(sim, both, SwordSkill), Is.True, "a sword and a shield");
        }

        [Test]
        public void AreMet_OtherWeapon_False()
        {
            using var sim = new SimTestWorld(Content());
            var axe = sim.Hire("axe", "warrior");
            sim.Equip(axe, "great_axe", Slot(EquipmentSlotKind.MainHand));
            var shield = sim.Hire("shield", "warrior");
            sim.Equip(shield, "wooden_shield", Slot(EquipmentSlotKind.OffHand));
            var bare = sim.Hire("bare", "warrior");

            Assert.That(AreMet(sim, axe, SwordSkill), Is.False, "a two-handed axe");
            Assert.That(AreMet(sim, shield, SwordSkill), Is.False, "a shield alone");
            Assert.That(AreMet(sim, bare, SwordSkill), Is.False, "empty hands");
        }

        /// <summary>Only the body armor's type counts (Yura, 2026-12-20): a heavy helmet over a robe is not heavy armor.</summary>
        [Test]
        public void AreMet_ArmorCountsBodyPieceOnly()
        {
            using var sim = new SimTestWorld(Content());
            var hero = sim.Hire("hero", "warrior");
            sim.Equip(hero, "iron_helmet", Slot(EquipmentSlotKind.Helmet));
            sim.Equip(hero, "cloth_armor", Slot(EquipmentSlotKind.Armor));

            Assert.That(Gear(sim, hero).Worn, Is.EqualTo(ArmorType.Robe));
            Assert.That(AreMet(sim, hero, HeavyPassive), Is.False, "a heavy helmet over a robe");

            sim.Equip(hero, HeavyArmor, Slot(EquipmentSlotKind.Armor));

            Assert.That(Gear(sim, hero).Worn, Is.EqualTo(ArmorType.Heavy));
            Assert.That(AreMet(sim, hero, HeavyPassive), Is.True, "heavy body armor");
        }

        /// <summary>A passive bound to both a weapon and an armor type needs both (Yura, 2026-12-21).</summary>
        [Test]
        public void AreMet_WeaponAndArmor_BothNeeded()
        {
            using var sim = new SimTestWorld(Content());
            var hero = sim.Hire("hero", "warrior");
            sim.Equip(hero, "wooden_shield", Slot(EquipmentSlotKind.OffHand));
            Assert.That(AreMet(sim, hero, ShieldPassive), Is.False, "a shield without light armor");

            sim.Equip(hero, "leather_armor", Slot(EquipmentSlotKind.Armor));
            Assert.That(AreMet(sim, hero, ShieldPassive), Is.True, "a shield and light armor");

            sim.Equip(hero, "rusty_sword", Slot(EquipmentSlotKind.OffHand));
            Assert.That(AreMet(sim, hero, ShieldPassive), Is.False, "light armor without a shield");
        }

        /// <summary>The test content with the three bound skills, a heavy body armor and a light one.</summary>
        private ContentDefinitions Content()
        {
            var content = new TestContent().Create();
            content.Skills.Add(new SkillDefinition { Key = SwordSkill, Target = SkillTarget.Enemy, Range = 0.5f, CooldownTicks = 50, DamagePercent = 120, Weapons = WeaponType.OneHandedSword | WeaponType.TwoHandedSword });
            content.Skills.Add(new SkillDefinition { Key = HeavyPassive, IsPassive = true, Armors = ArmorType.Heavy });
            content.Skills.Add(new SkillDefinition { Key = ShieldPassive, IsPassive = true, Weapons = WeaponType.Shield, Armors = ArmorType.Light });
            content.Items.Add(new ItemDefinition { Key = HeavyArmor, Kind = ItemKind.Equipment, MaxStack = 1, Equipment = EquipmentType.Armor, Armor = ArmorType.Heavy, Rank = 1, Price = 2000 });
            content.Items.Add(new ItemDefinition { Key = "leather_armor", Kind = ItemKind.Equipment, MaxStack = 1, Equipment = EquipmentType.Armor, Armor = ArmorType.Light, Price = 400 });
            return content;
        }

        private int Slot(EquipmentSlotKind kind)
        {
            return default(EquipmentLayout).SlotOf(kind);
        }

        private GearTypes Gear(SimTestWorld sim, Entity character)
        {
            var content = sim.GetSingleton<ContentDatabase>().Blob;
            return default(SkillRequirements).GearOf(sim.EntityManager.GetBuffer<EquipmentSlot>(character), ref content.Value);
        }

        private bool AreMet(SimTestWorld sim, Entity character, string skillKey)
        {
            var content = sim.GetSingleton<ContentDatabase>().Blob;
            ref var skill = ref content.Value.Skills[content.Value.FindSkill(new ContentId(skillKey))];
            return default(SkillRequirements).AreMet(ref skill, Gear(sim, character));
        }
    }
}
