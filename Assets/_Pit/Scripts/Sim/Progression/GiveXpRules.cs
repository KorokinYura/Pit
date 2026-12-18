#if UNITY_EDITOR || DEVELOPMENT_BUILD
namespace Pit.Sim.Progression
{
    /// <summary>The limit of a <see cref="GiveXpRequest"/>, for the simulation and the debug panel's field.</summary>
    public struct GiveXpRules
    {
        /// <summary>
        /// The most experience one request gives: a little more than from level 1 to level 100 at the shipped
        /// LevelingRules.XpBase (GiveXpTests pins it), so one give never makes LevelUpSystem loop through a huge number of
        /// levels and the stats of the level reached stay far from int's limit.
        /// </summary>
        public const long MaxAmount = 20_000_000;
    }
}
#endif
