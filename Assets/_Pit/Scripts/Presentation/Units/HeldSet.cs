using System;
using Pit.ContentAssets;
using Pit.Sim.Content;
using Pit.Sim.Items;

namespace Pit.Presentation.Units
{
    /// <summary>Which set of clips a character is drawn with, by the weapons in its hands.</summary>
    public sealed class HeldSet
    {
        private readonly ContentAssetIndex _assets;

        public HeldSet(ContentAssetIndex assets)
        {
            _assets = assets;
        }

        /// <summary><see cref="WeaponSet.OneHanded"/> also for empty hands, a weapon in the off hand alone and an unknown item.</summary>
        public WeaponSet Of(ReadOnlySpan<EquipmentSlot> equipment)
        {
            var mainHand = WeaponType.None;
            var offHand = WeaponType.None;
            foreach (var slot in equipment)
            {
                if (slot.Kind == EquipmentSlotKind.MainHand)
                {
                    mainHand = TypeOf(slot);
                }
                else if (slot.Kind == EquipmentSlotKind.OffHand)
                {
                    offHand = TypeOf(slot);
                }
            }

            switch (mainHand)
            {
                case WeaponType.PhysicalBow:
                case WeaponType.MagicBow:
                    return WeaponSet.Bow;
                case WeaponType.TwoHandedStaff:
                    return WeaponSet.Staff;
                case WeaponType.TwoHandedSword:
                case WeaponType.TwoHandedAxe:
                    return WeaponSet.TwoHanded;
                case WeaponType.Spear:
                    return offHand == WeaponType.Shield ? WeaponSet.SpearShield : WeaponSet.Spear;
                default:
                    return IsOneHanded(mainHand) && IsOneHanded(offHand) ? WeaponSet.Dual : WeaponSet.OneHanded;
            }
        }

        private WeaponType TypeOf(in EquipmentSlot slot) => _assets.TryGetItem(slot.ItemId, out var item) ? item.Weapon : WeaponType.None;

        private bool IsOneHanded(WeaponType type)
        {
            return type is WeaponType.OneHandedSword or WeaponType.OneHandedAxe or WeaponType.OneHandedStaff or WeaponType.Wand;
        }
    }
}
