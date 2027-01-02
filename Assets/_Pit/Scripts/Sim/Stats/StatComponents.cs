using Unity.Entities;

namespace Pit.Sim.Stats
{
    /// <summary>Stats before modifiers: class base plus level growth, or the enemy definition; in whole points.</summary>
    public struct BaseStats : IComponentData
    {
        public StatBlock Value;
    }

    /// <summary>A character's six base stats before modifiers: its class's. Only characters have it.</summary>
    public struct CharacterStats : IComponentData
    {
        public BaseStatBlock Value;
    }

    /// <summary>
    /// Stats after modifiers; what every rules system reads. MaxHp, both attacks, both defenses and BlockDefense are in
    /// hundredths of a point (StatRules.Point), the others as StatType says.
    /// </summary>
    public struct FinalStats : IComponentData
    {
        public StatBlock Value;
    }

    /// <summary>Enabled when base stats or modifiers changed; RecalculateStatsSystem rebuilds FinalStats and disables it.</summary>
    public struct StatsDirty : IComponentData, IEnableableComponent
    {
    }

    public struct Health : IComponentData
    {
        /// <summary>In hundredths of a point (StatRules.Point): a unit lives while any are left.</summary>
        public int Current;
    }
}
