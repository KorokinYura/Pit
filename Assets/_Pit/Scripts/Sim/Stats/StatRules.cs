using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Stats
{
    /// <summary>Singleton with stat balance values and the final stat formula.</summary>
    public struct StatRules : IComponentData
    {
        /// <summary>Lowest AttackSpeed and MoveSpeed any amount of slowing can reach.</summary>
        public int MinSpeedPercent;

        /// <summary>Per stat: (base + sum of flat) * (100 + sum of percent) / 100, never below 0 (speeds: MinSpeedPercent).</summary>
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
                MaxHp = Apply(baseStats.MaxHp, flat.MaxHp, percent.MaxHp, 0),
                Attack = Apply(baseStats.Attack, flat.Attack, percent.Attack, 0),
                Defense = Apply(baseStats.Defense, flat.Defense, percent.Defense, 0),
                DebuffResist = Apply(baseStats.DebuffResist, flat.DebuffResist, percent.DebuffResist, 0),
                AttackSpeed = Apply(baseStats.AttackSpeed, flat.AttackSpeed, percent.AttackSpeed, MinSpeedPercent),
                MoveSpeed = Apply(baseStats.MoveSpeed, flat.MoveSpeed, percent.MoveSpeed, MinSpeedPercent),
            };
        }

        private int Apply(int baseValue, int flat, int percent, int floor)
        {
            return math.max(floor, (baseValue + flat) * (100 + percent) / 100);
        }
    }
}
