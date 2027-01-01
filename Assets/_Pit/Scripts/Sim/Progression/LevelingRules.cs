using Pit.Sim.Stats;
using Unity.Entities;

namespace Pit.Sim.Progression
{
    /// <summary>Singleton with leveling balance values and formulas.</summary>
    public struct LevelingRules : IComponentData
    {
        public int XpBase;

        /// <summary>Experience needed to go from <paramref name="level"/> to the next one: XpBase * level * (level + 1).</summary>
        public long CalculateXpToNextLevel(int level)
        {
            return (long)XpBase * level * (level + 1);
        }

        /// <summary>
        /// Class base stats plus the growth of health and mana for every level above 1; nothing else grows here (StatRules raises
        /// both attacks, both defenses and the block defense by the level).
        /// </summary>
        public StatBlock CalculateBaseStats(in StatBlock baseStats, in StatBlock growthPerLevel, int level)
        {
            var stats = baseStats;
            stats.MaxHp += growthPerLevel.MaxHp * (level - 1);
            stats.MaxMana += growthPerLevel.MaxMana * (level - 1);
            return stats;
        }
    }
}
