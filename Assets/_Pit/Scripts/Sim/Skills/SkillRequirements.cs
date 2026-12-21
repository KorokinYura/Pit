using Pit.Sim.Content;
using Pit.Sim.Items;
using Unity.Entities;

namespace Pit.Sim.Skills
{
    /// <summary>
    /// Whether what a character holds and wears meets a skill's requirements (Yura, 2026-12-20/21): one of its weapon types
    /// in either hand, and its body armor of one of its armor types; a skill without one needs nothing. The one place of
    /// that rule: SkillUsability asks it for a use, ApplyPermanentStatsSystem for a passive's modifiers, the UI for dimming.
    /// <c>default(SkillRequirements)</c> is enough to call it.
    /// </summary>
    public struct SkillRequirements
    {
        /// <summary>
        /// The weapon types of both hands or'ed and the body armor's type, by the equipment layout's slots; an item missing
        /// from content counts as nothing.
        /// </summary>
        public GearTypes GearOf(DynamicBuffer<EquipmentSlot> equipment, ref ContentBlob content)
        {
            var layout = default(EquipmentLayout);
            int armorItem = ItemAt(equipment, layout.SlotOf(EquipmentSlotKind.Armor), ref content);
            return new GearTypes
            {
                Held = WeaponAt(equipment, layout.SlotOf(EquipmentSlotKind.MainHand), ref content) | WeaponAt(equipment, layout.SlotOf(EquipmentSlotKind.OffHand), ref content),
                Worn = armorItem >= 0 ? content.Items[armorItem].Armor : ArmorType.None,
            };
        }

        /// <summary>No weapon types, or one of them held; and no armor types, or the worn one among them.</summary>
        public bool AreMet(ref SkillBlob skill, GearTypes gear)
        {
            bool isWeaponMet = skill.Weapons == WeaponType.None || (skill.Weapons & gear.Held) != WeaponType.None;
            bool isArmorMet = skill.Armors == ArmorType.None || (skill.Armors & gear.Worn) != ArmorType.None;
            return isWeaponMet && isArmorMet;
        }

        /// <summary>Whether the skill needs any type at all, so a caller can skip reading the gear of a skill that needs none.</summary>
        public bool IsBound(ref SkillBlob skill)
        {
            return skill.Weapons != WeaponType.None || skill.Armors != ArmorType.None;
        }

        private WeaponType WeaponAt(DynamicBuffer<EquipmentSlot> equipment, int slot, ref ContentBlob content)
        {
            int item = ItemAt(equipment, slot, ref content);
            return item >= 0 ? content.Items[item].Weapon : WeaponType.None;
        }

        private int ItemAt(DynamicBuffer<EquipmentSlot> equipment, int slot, ref ContentBlob content)
        {
            return slot < equipment.Length && !equipment[slot].IsEmpty ? content.FindItem(equipment[slot].ItemId) : -1;
        }
    }
}
