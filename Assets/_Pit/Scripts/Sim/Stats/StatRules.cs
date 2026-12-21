using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Stats
{
    /// <summary>Singleton with stat balance values and the final stat formula.</summary>
    public struct StatRules : IComponentData
    {
        /// <summary>Lowest AttackSpeed, CastSpeed and MoveSpeed any amount of slowing can reach.</summary>
        public int MinSpeedPercent;

        /// <summary>Crit chances are permille, so they never go above this.</summary>
        public const int MaxCritChance = 1000;

        /// <summary>A crit never hits weaker than a normal hit.</summary>
        public const int MinCritPower = 100;

        /// <summary>
        /// MaxHp never drops to 0: health is clamped to MaxHp, so a MaxHp of 0 would kill the unit with no damage and
        /// credit the kill to whoever hit it last.
        /// </summary>
        public const int MinMaxHp = 1;

        /// <summary>
        /// Per stat: (base + sum of flat) * (100 + sum of percent) / 100, never below 0 (MaxHp: 1, so modifiers alone
        /// never kill; speeds: MinSpeedPercent; crit powers: MinCritPower); crit chances never above MaxCritChance.
        /// </summary>
        public StatBlock CalculateFinalStats(in StatBlock baseStats, DynamicBuffer<StatModifier> modifiers)
        {
            var flat = default(StatBlock);
            var percent = default(StatBlock);
            for (int i = 0; i < modifiers.Length; i++)
            {
                var modifier = modifiers[i];
                flat.Set(modifier.Stat, flat.Get(modifier.Stat) + modifier.Flat);
                percent.Set(modifier.Stat, percent.Get(modifier.Stat) + modifier.Percent);
            }

            return new StatBlock
            {
                MaxHp = Apply(baseStats.MaxHp, flat.MaxHp, percent.MaxHp, MinMaxHp),
                Attack = Apply(baseStats.Attack, flat.Attack, percent.Attack, 0),
                Defense = Apply(baseStats.Defense, flat.Defense, percent.Defense, 0),
                DebuffResist = Apply(baseStats.DebuffResist, flat.DebuffResist, percent.DebuffResist, 0),
                AttackSpeed = Apply(baseStats.AttackSpeed, flat.AttackSpeed, percent.AttackSpeed, MinSpeedPercent),
                CastSpeed = Apply(baseStats.CastSpeed, flat.CastSpeed, percent.CastSpeed, MinSpeedPercent),
                MoveSpeed = Apply(baseStats.MoveSpeed, flat.MoveSpeed, percent.MoveSpeed, MinSpeedPercent),
                BasicCritChance = ApplyChance(baseStats.BasicCritChance, flat.BasicCritChance, percent.BasicCritChance),
                BasicCritPower = Apply(baseStats.BasicCritPower, flat.BasicCritPower, percent.BasicCritPower, MinCritPower),
                PhysicalCritChance = ApplyChance(baseStats.PhysicalCritChance, flat.PhysicalCritChance, percent.PhysicalCritChance),
                PhysicalCritPower = Apply(baseStats.PhysicalCritPower, flat.PhysicalCritPower, percent.PhysicalCritPower, MinCritPower),
                MagicCritChance = ApplyChance(baseStats.MagicCritChance, flat.MagicCritChance, percent.MagicCritChance),
                MagicCritPower = Apply(baseStats.MagicCritPower, flat.MagicCritPower, percent.MagicCritPower, MinCritPower),
                MagicAttack = Apply(baseStats.MagicAttack, flat.MagicAttack, percent.MagicAttack, 0),
                MagicDefense = Apply(baseStats.MagicDefense, flat.MagicDefense, percent.MagicDefense, 0),
            };
        }

        private int ApplyChance(int baseValue, int flat, int percent)
        {
            return math.min(MaxCritChance, Apply(baseValue, flat, percent, 0));
        }

        private int Apply(int baseValue, int flat, int percent, int floor)
        {
            return math.max(floor, (baseValue + flat) * (100 + percent) / 100);
        }
    }
}
