#if UNITY_EDITOR || DEVELOPMENT_BUILD
namespace Pit.Sim.Roster
{
    /// <summary>
    /// The words of the group test tools' refusals that more than one place says: <see cref="HealGroupSystem"/>,
    /// Pit.Sim.Combat.KillEnemiesSystem and the debug panel's tooltips. A Burst system assigns one to a FixedString (never
    /// <c>new FixedString…(…)</c>, BC1016). Only in the editor and development builds.
    /// </summary>
    public struct TestToolRefusals
    {
        /// <summary>The group is in no location: nothing to kill there and nobody to heal.</summary>
        public const string GroupInVillage = "The group is in the village.";
        /// <summary>Every member of the group is alive at full health and mana.</summary>
        public const string EveryoneWhole = "Everyone is whole.";
    }
}
#endif
