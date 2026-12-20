using Pit.Sim.Content;
using Pit.Sim.Skills;
using Unity.Entities;

namespace Pit.Sim.Items
{
    /// <summary>
    /// Rules that tie equipment types to slots. <c>default(EquipmentFit)</c> is enough to call them.
    /// </summary>
    public struct EquipmentFit
    {
        /// <summary>Whether an item has a rank: main-slot equipment only (see <see cref="IsMain"/>).</summary>
        public bool HasRank(ItemKind kind, EquipmentType type)
        {
            return kind == ItemKind.Equipment && IsMain(type);
        }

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

        /// <summary>Whether items of the type carry a weapon type: weapons and shields.</summary>
        public bool HasWeaponType(EquipmentType type)
        {
            return type == EquipmentType.OneHandedWeapon || type == EquipmentType.TwoHandedWeapon || type == EquipmentType.Shield;
        }

        /// <summary>Whether items of the type carry an armor type: the helmet, the armor, the gloves and the boots.</summary>
        public bool HasArmorType(EquipmentType type)
        {
            return type == EquipmentType.Helmet || type == EquipmentType.Armor || type == EquipmentType.Gloves || type == EquipmentType.Boots;
        }

        /// <summary>
        /// The equipment type a weapon type takes (Yura, 2026-12-20: the type decides the hands): one hand for the one-handed
        /// sword, axe and staff and the wand, two for the two-handed sword, axe and staff, the spear [builder] and both bows;
        /// the shield is a shield. None for no type or several.
        /// </summary>
        public EquipmentType EquipmentTypeOf(WeaponType weapon)
        {
            switch (weapon)
            {
                case WeaponType.OneHandedSword:
                case WeaponType.OneHandedAxe:
                case WeaponType.OneHandedStaff:
                case WeaponType.Wand:
                    return EquipmentType.OneHandedWeapon;
                case WeaponType.TwoHandedSword:
                case WeaponType.TwoHandedAxe:
                case WeaponType.Spear:
                case WeaponType.PhysicalBow:
                case WeaponType.MagicBow:
                case WeaponType.TwoHandedStaff:
                    return EquipmentType.TwoHandedWeapon;
                case WeaponType.Shield:
                    return EquipmentType.Shield;
                default:
                    return EquipmentType.None;
            }
        }

        /// <summary>Whether a main-hand item of the type needs the off hand empty (a two-handed weapon).</summary>
        public bool BlocksOffHand(EquipmentType type)
        {
            return type == EquipmentType.TwoHandedWeapon;
        }

        /// <summary>
        /// Whether two hands may hold these together (None for an empty hand): a two-handed main hand needs the off hand
        /// empty, and a one-handed weapon in the off hand needs a known skill that allows dual wield.
        /// </summary>
        public bool AreHandsValid(EquipmentType mainHand, EquipmentType offHand, bool mayDualWield)
        {
            if (offHand == EquipmentType.None)
            {
                return true;
            }

            return !BlocksOffHand(mainHand) && (offHand != EquipmentType.OneHandedWeapon || mayDualWield);
        }

        /// <summary>Whether one of the known skills allows a one-handed weapon in the off hand (SkillBlob.AllowsDualWield).</summary>
        public bool AllowsDualWield(ref ContentBlob content, DynamicBuffer<KnownSkill> known)
        {
            for (int i = 0; i < known.Length; i++)
            {
                if (AllowsDualWield(ref content, known[i].SkillId))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Whether a skill allows a one-handed weapon in the off hand; an unknown id doesn't.</summary>
        public bool AllowsDualWield(ref ContentBlob content, ContentId skillId)
        {
            int skill = content.FindSkill(skillId);
            return skill >= 0 && content.Skills[skill].AllowsDualWield;
        }

        /// <summary>
        /// One-handed weapons fit either hand (the off hand only as <see cref="AreHandsValid"/> allows), two-handed weapons
        /// the main hand, shields the off hand; every other type fits the slot kind of the same name.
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
