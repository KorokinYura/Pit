using Pit.Sim.Content;
using Pit.Sim.Items;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Skills
{
    /// <summary>
    /// Whether what a character holds and wears meets a skill's requirements (Yura, 2026-12-20/21): one of its weapon types
    /// in either hand (of a skill that NeedsPair in each), and its body armor of one of its armor types; a skill without one needs nothing. The one place of
    /// that rule: SkillUsability asks it for a use, PermanentStats for a passive's modifiers, the UI for dimming.
    /// <c>default(SkillRequirements)</c> is enough to call it.
    /// </summary>
    public struct SkillRequirements
    {
        /// <summary>
        /// The words of a refusal for unmet requirements, written once: a slot used by hand (HandUseRefusal) and a toggle
        /// switched on (SwitchToggleSystem) say the same.
        /// </summary>
        public const string NotMet = "Requirements not met.";

        /// <summary>
        /// The weapon types of both hands or'ed, whether they are a pair, and the body armor's type, by the equipment layout's slots; an item missing
        /// from content counts as nothing.
        /// </summary>
        public GearTypes GearOf(DynamicBuffer<EquipmentSlot> equipment, ref ContentBlob content)
        {
            return GearOf(equipment.AsNativeArray(), ref content);
        }

        /// <summary>The same of gear nobody wears yet (a hire's, HireStats).</summary>
        public GearTypes GearOf(NativeArray<EquipmentSlot> equipment, ref ContentBlob content)
        {
            var layout = default(EquipmentLayout);
            var mainHand = WeaponAt(equipment, layout.SlotOf(EquipmentSlotKind.MainHand), ref content);
            var offHand = WeaponAt(equipment, layout.SlotOf(EquipmentSlotKind.OffHand), ref content);
            int armorItem = ItemAt(equipment, layout.SlotOf(EquipmentSlotKind.Armor), ref content);
            return new GearTypes
            {
                Held = mainHand | offHand,
                IsPair = IsArm(mainHand) && IsArm(offHand),
                Worn = armorItem >= 0 ? content.Items[armorItem].Armor : ArmorType.None,
            };
        }

        /// <summary>No weapon types, or one of them held, with NeedsPair one in each hand; and no armor types, or the worn one among them.</summary>
        public bool AreMet(ref SkillBlob skill, GearTypes gear)
        {
            return IsWeaponMet(skill.Weapons, skill.NeedsPair, gear) && IsArmorMet(skill.Armors, gear.Worn);
        }

        /// <summary>The weapon half of <see cref="AreMet"/>, for a caller that tells it apart (the tooltip's line).</summary>
        public bool IsWeaponMet(WeaponType needed, bool needsPair, GearTypes gear)
        {
            bool isHeld = needed == WeaponType.None || (needed & gear.Held) != WeaponType.None;
            return isHeld && (!needsPair || (gear.IsPair && (gear.Held & ~needed) == WeaponType.None));
        }

        /// <summary>The armor half of <see cref="AreMet"/>.</summary>
        public bool IsArmorMet(ArmorType needed, ArmorType worn)
        {
            return needed == ArmorType.None || (needed & worn) != ArmorType.None;
        }

        /// <summary>Whether the skill needs any type at all, so a caller can skip reading the gear of a skill that needs none.</summary>
        public bool IsBound(ref SkillBlob skill)
        {
            return skill.Weapons != WeaponType.None || skill.Armors != ArmorType.None;
        }

        /// <summary>A weapon to strike with, no shield.</summary>
        private bool IsArm(WeaponType held)
        {
            return held != WeaponType.None && held != WeaponType.Shield;
        }

        private WeaponType WeaponAt(NativeArray<EquipmentSlot> equipment, int slot, ref ContentBlob content)
        {
            int item = ItemAt(equipment, slot, ref content);
            return item >= 0 ? content.Items[item].Weapon : WeaponType.None;
        }

        private int ItemAt(NativeArray<EquipmentSlot> equipment, int slot, ref ContentBlob content)
        {
            return slot < equipment.Length && !equipment[slot].IsEmpty ? content.FindItem(equipment[slot].ItemId) : -1;
        }
    }
}
