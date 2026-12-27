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
        /// One point in the hundredths that health, damage, heals and the final MaxHp, attacks and defenses are counted in.
        /// Base stats, modifiers and content assets are in whole points: only this struct, the content builders and
        /// SimConfigAuthoring turn them into hundredths.
        /// </summary>
        public const int Point = 100;

        /// <summary>
        /// MaxHp never drops to 0: health is clamped to MaxHp, so a MaxHp of 0 would kill the unit with no damage and
        /// credit the kill to whoever hit it last.
        /// </summary>
        public const int MinMaxHp = Point;

        /// <summary>A hit is divided by its defense (CombatRules.CalculateDamage), so no modifiers take a defense to 0.</summary>
        public const int MinDefense = Point;

        /// <summary>
        /// Per stat: (base + sum of flat) * (100 + sum of percent) / 100, each factor from 0 up, so two debuffs never multiply
        /// into a gain (only DamageDealt's first may be negative: it is a cut), and never below 0 (MaxHp: MinMaxHp, so modifiers alone
        /// never kill; defenses: MinDefense; speeds: MinSpeedPercent; crit powers: MinCritPower; DamageDealt: MinDamageDealt);
        /// crit chances never above MaxCritChance, Resistance never above MaxResistance. MaxHp, both attacks and both defenses
        /// come out in hundredths (<see cref="Point"/>). The regenerations have no base: they start from their share of the
        /// final maximum (<see cref="ApplyRegen"/>).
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

            return Combine(baseStats, flat, percent);
        }

        /// <summary>The final stats of a unit without modifiers: what it has until they are first counted (StatsDirty).</summary>
        public StatBlock CalculateFinalStats(in StatBlock baseStats)
        {
            return Combine(baseStats, default, default);
        }

        private StatBlock Combine(in StatBlock baseStats, in StatBlock flat, in StatBlock percent)
        {
            int maxHp = ApplyInHundredths(baseStats.MaxHp, flat.MaxHp, percent.MaxHp, MinMaxHp);
            int maxMana = Apply(baseStats.MaxMana, flat.MaxMana, percent.MaxMana, 0);
            return new StatBlock
            {
                MaxHp = maxHp,
                Attack = ApplyInHundredths(baseStats.Attack, flat.Attack, percent.Attack, 0),
                Defense = ApplyInHundredths(baseStats.Defense, flat.Defense, percent.Defense, MinDefense),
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
                MagicAttack = ApplyInHundredths(baseStats.MagicAttack, flat.MagicAttack, percent.MagicAttack, 0),
                MagicDefense = ApplyInHundredths(baseStats.MagicDefense, flat.MagicDefense, percent.MagicDefense, MinDefense),
                MaxMana = maxMana,
                HpRegen = ApplyRegen(maxHp, HpRegenPermille, flat.HpRegen, percent.HpRegen),
                ManaRegen = ApplyRegen((long)maxMana * Point, ManaRegenPermille, flat.ManaRegen, percent.ManaRegen),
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
        /// <param name="max">In hundredths; in long, as a huge MaxMana in them is above int.MaxValue.</param>
        private int ApplyRegen(long max, int permille, int flat, int percent)
        {
            long hundredths = math.max(0L, max * permille / 1000 + (long)flat * Point);
            return (int)math.min(hundredths * PercentFactor(percent) / 100, int.MaxValue);
        }

        /// <summary>
        /// <see cref="Apply"/> of whole points, in hundredths: a percent's hundredths are the point's, so nothing is rounded.
        /// </summary>
        private int ApplyInHundredths(int baseValue, int flat, int percent, int floor)
        {
            long hundredths = math.max(0L, (long)baseValue + flat) * PercentFactor(percent);
            return (int)math.clamp(hundredths, floor, int.MaxValue);
        }

        private int Apply(int baseValue, int flat, int percent, int floor)
        {
            int sum = baseValue + flat;
            // Only a stat that may be negative (DamageDealt) keeps a sum below 0.
            if (floor >= 0)
            {
                sum = math.max(0, sum);
            }

            return math.max(floor, sum * PercentFactor(percent) / 100);
        }

        private int PercentFactor(int percent)
        {
            return math.max(0, 100 + percent);
        }
    }
}
