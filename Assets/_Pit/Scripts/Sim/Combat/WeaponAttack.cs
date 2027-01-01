using Pit.Sim.Content;
using Pit.Sim.Items;
using Unity.Entities;

namespace Pit.Sim.Combat
{
    /// <summary>
    /// Which skill a character's basic attack is (Plan 06 M5): the one its main-hand item names (a bow's shot or a
    /// spear's blow, for any class), else its class's. The one place of that rule, for the AI and for whoever shows it; an attack already begun
    /// keeps its own (Swing.SkillId), whatever the hand holds at its impact. <c>default(WeaponAttack)</c> is enough to call
    /// it.
    /// </summary>
    public struct WeaponAttack
    {
        /// <summary>None only for a class missing from content; an item missing from it counts as an empty hand.</summary>
        public ContentId Of(ContentId classId, DynamicBuffer<EquipmentSlot> equipment, ref ContentBlob content)
        {
            int slot = default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand);
            int item = slot < equipment.Length && !equipment[slot].IsEmpty ? content.FindItem(equipment[slot].ItemId) : -1;
            if (item >= 0 && !content.Items[item].BasicAttackSkillId.IsNone)
            {
                return content.Items[item].BasicAttackSkillId;
            }

            int characterClass = content.FindClass(classId);
            return characterClass >= 0 ? content.Classes[characterClass].BasicAttackSkillId : default;
        }
    }
}
