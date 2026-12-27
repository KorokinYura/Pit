using Unity.Entities;

namespace Pit.Sim.Stats
{
    /// <summary>
    /// What a character's two hands hold (ApplyPermanentStatsSystem writes it with the permanent modifiers); an empty hand and
    /// one with a shield hold no weapon. StatRules makes the base of both attacks and the weapon's speed of it.
    /// </summary>
    public struct HeldWeapons : IComponentData
    {
        public HeldWeapon MainHand;
        public HeldWeapon OffHand;

        /// <summary>A weapon in each hand.</summary>
        public bool IsPair => MainHand.IsWeapon && OffHand.IsWeapon;
    }

    /// <summary>A weapon's own numbers, in whole points, its enhancement included.</summary>
    public struct HeldWeapon
    {
        public int Attack;
        public int MagicAttack;
        /// <summary>Percent; the bake gives every weapon one above 0, so 0 is no weapon.</summary>
        public int AttackSpeed;

        public bool IsWeapon => AttackSpeed > 0;
    }
}
