using System;

namespace Pit.Sim.Content
{
    /// <summary>
    /// A weapon's type (Yura, 2026-12-20): it decides one hand or two (EquipmentFit.EquipmentTypeOf) and the skills tied to
    /// it. Flags so that a skill can need any of several; an item holds exactly one. Values are saved in assets: never
    /// renumbered. Append only; add a new value to ContentBlobBuilder.KnownWeaponTypes (its known bits, highest Wand),
    /// which the item and skill checks share.
    /// </summary>
    [Flags]
    public enum WeaponType
    {
        None = 0,
        OneHandedSword = 1,
        TwoHandedSword = 2,
        OneHandedAxe = 4,
        TwoHandedAxe = 8,
        Spear = 16,
        Shield = 32,
        PhysicalBow = 64,
        MagicBow = 128,
        OneHandedStaff = 256,
        TwoHandedStaff = 512,
        Wand = 1024,
    }
}
