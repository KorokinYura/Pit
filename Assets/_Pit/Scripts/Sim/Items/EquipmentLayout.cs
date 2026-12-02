using Pit.Sim.Content;

namespace Pit.Sim.Items
{
    /// <summary>
    /// The fixed order of a character's equipment slots; <c>default(EquipmentLayout)</c> is enough to read it.
    /// Saves store slot indices, so the table only ever grows by appending: a slot's index never changes.
    /// </summary>
    public struct EquipmentLayout
    {
        public int Count => 11;

        public EquipmentSlotKind KindAt(int index)
        {
            switch (index)
            {
                case 0: return EquipmentSlotKind.MainHand;
                case 1: return EquipmentSlotKind.OffHand;
                case 2: return EquipmentSlotKind.Helmet;
                case 3: return EquipmentSlotKind.Armor;
                case 4: return EquipmentSlotKind.Gloves;
                case 5: return EquipmentSlotKind.Boots;
                case 6: return EquipmentSlotKind.Ring;
                case 7: return EquipmentSlotKind.Ring;
                case 8: return EquipmentSlotKind.Earring;
                case 9: return EquipmentSlotKind.Earring;
                case 10: return EquipmentSlotKind.Necklace;
                default: return EquipmentSlotKind.None;
            }
        }
    }
}
