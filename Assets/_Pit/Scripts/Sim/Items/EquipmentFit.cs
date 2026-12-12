using Pit.Sim.Content;

namespace Pit.Sim.Items
{
    /// <summary>
    /// Rules that tie equipment types to slots. <c>default(EquipmentFit)</c> is enough to call them.
    /// </summary>
    public struct EquipmentFit
    {
        /// <summary>
        /// Main slots are the ones drawn on the character: weapons, shields, armor pieces and the cloak. Only they have
        /// ranks and scroll enhancement; jewelry only adds stats.
        /// </summary>
        public bool IsMain(EquipmentType type)
        {
            switch (type)
            {
                case EquipmentType.OneHandedWeapon:
                case EquipmentType.TwoHandedWeapon:
                case EquipmentType.Shield:
                case EquipmentType.Helmet:
                case EquipmentType.Armor:
                case EquipmentType.Gloves:
                case EquipmentType.Boots:
                case EquipmentType.Cloak:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Whether a scroll of a rank and category enhances an item of a rank and type: the same rank, and the type's category.</summary>
        public bool IsScrollFor(int scrollRank, ScrollCategory scrollCategory, int itemRank, EquipmentType itemType)
        {
            return scrollCategory != ScrollCategory.None && scrollRank == itemRank && scrollCategory == ScrollCategoryOf(itemType);
        }

        /// <summary>The scroll category that enhances the type: weapons, or shields, armor pieces and cloaks; None for jewelry.</summary>
        public ScrollCategory ScrollCategoryOf(EquipmentType type)
        {
            switch (type)
            {
                case EquipmentType.OneHandedWeapon:
                case EquipmentType.TwoHandedWeapon:
                    return ScrollCategory.Weapon;
                case EquipmentType.Shield:
                case EquipmentType.Helmet:
                case EquipmentType.Armor:
                case EquipmentType.Gloves:
                case EquipmentType.Boots:
                case EquipmentType.Cloak:
                    return ScrollCategory.Armor;
                default:
                    return ScrollCategory.None;
            }
        }

        /// <summary>Whether a main-hand item of the type needs the off hand empty (a two-handed weapon).</summary>
        public bool BlocksOffHand(EquipmentType type)
        {
            return type == EquipmentType.TwoHandedWeapon;
        }

        /// <summary>
        /// One-handed weapons fit either hand, two-handed weapons the main hand, shields the
        /// off hand; every other type fits the slot kind of the same name.
        /// </summary>
        public bool Fits(EquipmentType type, EquipmentSlotKind slot)
        {
            switch (type)
            {
                case EquipmentType.OneHandedWeapon:
                    return slot == EquipmentSlotKind.MainHand || slot == EquipmentSlotKind.OffHand;
                case EquipmentType.TwoHandedWeapon:
                    return slot == EquipmentSlotKind.MainHand;
                case EquipmentType.Shield:
                    return slot == EquipmentSlotKind.OffHand;
                case EquipmentType.Helmet:
                    return slot == EquipmentSlotKind.Helmet;
                case EquipmentType.Armor:
                    return slot == EquipmentSlotKind.Armor;
                case EquipmentType.Gloves:
                    return slot == EquipmentSlotKind.Gloves;
                case EquipmentType.Boots:
                    return slot == EquipmentSlotKind.Boots;
                case EquipmentType.Ring:
                    return slot == EquipmentSlotKind.Ring;
                case EquipmentType.Earring:
                    return slot == EquipmentSlotKind.Earring;
                case EquipmentType.Necklace:
                    return slot == EquipmentSlotKind.Necklace;
                case EquipmentType.Cloak:
                    return slot == EquipmentSlotKind.Cloak;
                default:
                    return false;
            }
        }
    }
}
