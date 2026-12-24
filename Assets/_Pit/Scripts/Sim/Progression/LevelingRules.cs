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

        /// <summary>Class base stats plus growth for every level above 1.</summary>
        public StatBlock CalculateBaseStats(in StatBlock baseStats, in StatBlock growthPerLevel, int level)
        {
            int levelsGained = level - 1;
            return new StatBlock
            {
                MaxHp = baseStats.MaxHp + growthPerLevel.MaxHp * levelsGained,
                Attack = baseStats.Attack + growthPerLevel.Attack * levelsGained,
                Defense = baseStats.Defense + growthPerLevel.Defense * levelsGained,
                DebuffResist = baseStats.DebuffResist + growthPerLevel.DebuffResist * levelsGained,
                AttackSpeed = baseStats.AttackSpeed + growthPerLevel.AttackSpeed * levelsGained,
                CastSpeed = baseStats.CastSpeed + growthPerLevel.CastSpeed * levelsGained,
                MoveSpeed = baseStats.MoveSpeed + growthPerLevel.MoveSpeed * levelsGained,
                BasicCritChance = baseStats.BasicCritChance + growthPerLevel.BasicCritChance * levelsGained,
                BasicCritPower = baseStats.BasicCritPower + growthPerLevel.BasicCritPower * levelsGained,
                PhysicalCritChance = baseStats.PhysicalCritChance + growthPerLevel.PhysicalCritChance * levelsGained,
                PhysicalCritPower = baseStats.PhysicalCritPower + growthPerLevel.PhysicalCritPower * levelsGained,
                MagicCritChance = baseStats.MagicCritChance + growthPerLevel.MagicCritChance * levelsGained,
                MagicCritPower = baseStats.MagicCritPower + growthPerLevel.MagicCritPower * levelsGained,
                MagicAttack = baseStats.MagicAttack + growthPerLevel.MagicAttack * levelsGained,
                MagicDefense = baseStats.MagicDefense + growthPerLevel.MagicDefense * levelsGained,
                // A regeneration, ShotRange, DamageDealt and ShotMagic have no base to grow (UnitContentChecks): StatRules starts the former from the maximum.
                MaxMana = baseStats.MaxMana + growthPerLevel.MaxMana * levelsGained,
                Resistance = baseStats.Resistance + growthPerLevel.Resistance * levelsGained,
            };
        }
    }
}
