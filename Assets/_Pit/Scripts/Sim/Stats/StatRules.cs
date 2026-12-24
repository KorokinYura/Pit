using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Stats
{
    /// <summary>Singleton with stat balance values and the final stat formula.</summary>
    public struct StatRules : IComponentData
    {
        /// <summary>Lowest AttackSpeed, CastSpeed and MoveSpeed any amount of slowing can reach.</summary>
        public int MinSpeedPercent;

        /// <summary>The share of the final MaxHp a unit regains at every regeneration step, in permille.</summary>
        public int HpRegenPermille;

        /// <summary>The share of the final MaxMana a unit regains at every regeneration step, in permille.</summary>
        public int ManaRegenPermille;

        /// <summary>Crit chances are permille, so they never go above this.</summary>
        public const int MaxCritChance = 1000;

        /// <summary>A crit never hits weaker than a normal hit.</summary>
        public const int MinCritPower = 100;

        /// <summary>DamageDealt takes at most all of a hit's damage.</summary>
        public const int MinDamageDealt = -100;

        /// <summary>Percent: at this Resistance no control or debuff lands at all.</summary>
        public const int MaxResistance = 100;

        /// <summary>
        /// MaxHp never drops to 0: health is clamped to MaxHp, so a MaxHp of 0 would kill the unit with no damage and
        /// credit the kill to whoever hit it last.
        /// </summary>
        public const int MinMaxHp = 1;

        /// <summary>
        /// Per stat: (base + sum of flat) * (100 + sum of percent) / 100, never below 0 (MaxHp: 1, so modifiers alone never
        /// kill; speeds: MinSpeedPercent; crit powers: MinCritPower; DamageDealt: MinDamageDealt); crit chances never above
        /// MaxCritChance, Resistance never above MaxResistance. The regenerations have no base: they start from their share
        /// of the final maximum (<see cref="ApplyRegen"/>).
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

            int maxHp = Apply(baseStats.MaxHp, flat.MaxHp, percent.MaxHp, MinMaxHp);
            int maxMana = Apply(baseStats.MaxMana, flat.MaxMana, percent.MaxMana, 0);
            return new StatBlock
            {
                MaxHp = maxHp,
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
                MaxMana = maxMana,
                HpRegen = ApplyRegen(maxHp, HpRegenPermille, flat.HpRegen, percent.HpRegen),
                ManaRegen = ApplyRegen(maxMana, ManaRegenPermille, flat.ManaRegen, percent.ManaRegen),
                ShotRange = Apply(baseStats.ShotRange, flat.ShotRange, percent.ShotRange, 0),
                DamageDealt = Apply(baseStats.DamageDealt, flat.DamageDealt, percent.DamageDealt, MinDamageDealt),
                Resistance = math.min(MaxResistance, Apply(baseStats.Resistance, flat.Resistance, percent.Resistance, 0)),
                ShotMagic = Apply(baseStats.ShotMagic, flat.ShotMagic, percent.ShotMagic, 0),
            };
        }

        private int ApplyChance(int baseValue, int flat, int percent)
        {
            return math.min(MaxCritChance, Apply(baseValue, flat, percent, 0));
        }

        /// <summary>
        /// A regeneration in hundredths of a point per step, so 1% of 105 is not lost: (the share of the maximum + the sum of
        /// flat, in whole points) * (100 + sum of percent) / 100, never below 0.
        /// </summary>
        private int ApplyRegen(int max, int permille, int flat, int percent)
        {
            // In long: the share of a huge maximum is above int.MaxValue hundredths.
            long hundredths = (long)max * permille / 10 + flat * 100L;
            return (int)math.clamp(hundredths * (100 + percent) / 100, 0L, int.MaxValue);
        }

        private int Apply(int baseValue, int flat, int percent, int floor)
        {
            return math.max(floor, (baseValue + flat) * (100 + percent) / 100);
        }
    }
}
