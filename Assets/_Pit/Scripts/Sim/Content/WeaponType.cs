using System;

namespace Pit.Sim.Content
{
    /// <summary>
    /// A weapon's type (Yura, 2026-12-20): it decides one hand or two (EquipmentFit.EquipmentTypeOf) and the skills tied to
    /// it. Flags so that a skill can need any of several; an item holds exactly one. Values are saved in assets: never
    /// renumbered. Append only; add a new value to ContentBlobBuilder.KnownWeaponTypes (its known bits, highest
    /// TwoHandedStaff), which the item and skill checks share.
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
        // 1024 was the wand (gone, Yura 2026-12-28). It stays unused: the next type is 2048, and 1024 no known bit.
    }
}
