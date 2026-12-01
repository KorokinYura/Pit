using Unity.Entities;

namespace Pit.Sim.Stats
{
    /// <summary>Stats before modifiers: class base plus level growth, or the enemy definition.</summary>
    public struct BaseStats : IComponentData
    {
        public StatBlock Value;
    }

    /// <summary>Stats after modifiers; what every rules system reads.</summary>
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
        public int Current;
    }
}
