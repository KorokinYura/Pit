using Pit.Sim.Content;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Effects
{
    /// <summary>Singleton with effect balance values and formulas.</summary>
    public struct EffectRules : IComponentData
    {
        /// <summary>DebuffResist at which a debuff lands half as often as its base chance.</summary>
        public int HalfChanceResist;

        /// <summary>
        /// Whether what goes by the second happens on this tick, for everyone at once: the drains of toggles and the heal
        /// numbers of an enemy led out (LedOut).
        /// <paramref name="ticksPerSecond"/> is SimConfig.TicksPerSecond.
        /// </summary>
        public bool IsSecondTick(uint tick, int ticksPerSecond)
        {
            return tick % (uint)ticksPerSecond == 0;
        }

        /// <summary>
        /// Whether an effect's damage or healing over time hits on this tick: every <paramref name="intervalTicks"/>
        /// (EffectBlob.HitIntervalTicks) by the clock, for everyone at once. Not counted from the application, so a refresh
        /// never holds the next hit back.
        /// </summary>
        public bool IsHitTick(uint tick, int intervalTicks)
        {
            return tick % (uint)intervalTicks == 0;
        }

        /// <summary>chancePermille * HalfChanceResist / (HalfChanceResist + debuffResist).</summary>
        public int CalculateLandChancePermille(int chancePermille, int debuffResist)
        {
            return chancePermille * HalfChanceResist / (HalfChanceResist + debuffResist);
        }

        /// <summary>
        /// The time of a control or a debuff on a unit with this <paramref name="resistance"/> (StatBlock.Resistance, 0…100): that
        /// percent less, rounded down; an endless one stays endless.
        /// </summary>
        public int ShortenedTicks(int fullTicks, int resistance)
        {
            return fullTicks == ActiveEffect.Endless ? fullTicks : (int)((long)fullTicks * (StatRules.MaxResistance - resistance) / 100);
        }

        /// <summary>
        /// ShortenedTicks of damage over time, by whole hits: the nearest multiple of its interval, a half up, and at least one
        /// below the full resistance. Its hits come by the clock (IsHitTick), so only a multiple makes the same number of them
        /// whenever it lands.
        /// </summary>
        public int ShortenedHitTicks(int fullTicks, int intervalTicks, int resistance)
        {
            if (fullTicks == ActiveEffect.Endless)
            {
                return fullTicks;
            }

            if (resistance >= StatRules.MaxResistance)
            {
                return 0;
            }

            long hits = ((long)fullTicks * (StatRules.MaxResistance - resistance) + 50L * intervalTicks) / (100L * intervalTicks);
            return (int)math.max(1L, hits) * intervalTicks;
        }

        /// <summary>The way a unit with this <paramref name="resistance"/> is knocked back: that percent less.</summary>
        public float ShortenedDistance(float distance, int resistance)
        {
            return distance * (StatRules.MaxResistance - resistance) / 100f;
        }

        /// <summary>
        /// An effect value (a modifier's flat or percent part, a hit's percent of attack) at a strength of
        /// <paramref name="powerPercent"/>: value * powerPercent / 100, rounded toward zero.
        /// </summary>
        public int ScaleByPower(int value, int powerPercent)
        {
            return (int)((long)value * powerPercent / 100);
        }

        /// <summary>The effect asset's modifier at a strength of <paramref name="powerPercent"/>: its flat and percent parts each scaled (ScaleByPower).</summary>
        public StatModifier ScaleModifier(StatModifier modifier, int powerPercent)
        {
            modifier.Flat = ScaleByPower(modifier.Flat, powerPercent);
            modifier.Percent = ScaleByPower(modifier.Percent, powerPercent);
            return modifier;
        }

        /// <summary>
        /// What a hit of the effect would take, or give for one that heals, landed by a source with these stats
        /// (CalculateHitDamage): only one that heals counts the HealDealt. 0 for an effect without hits.
        /// </summary>
        public int CalculateHit(ref EffectBlob effect, int attack, int magicAttack, int healDealt, int powerPercent)
        {
            return CalculateHitDamage(attack, effect.HitAttackPercent, magicAttack, effect.HitMagicAttackPercent, powerPercent, effect.HitsHeal ? healDealt : 0);
        }

        /// <summary>
        /// What a hit of damage or healing over time comes to (ActiveEffect.HitDamage): the percents of its source's physical
        /// and magic attack together, the magic part raised by <paramref name="healDealt"/> percent, at a strength of
        /// <paramref name="powerPercent"/>, in hundredths as the attacks, rounded down once at the end; at least a whole point
        /// when either percent is above 0, else 0.
        /// </summary>
        public int CalculateHitDamage(int attack, int attackPercent, int magicAttack, int magicPercent, int powerPercent, int healDealt)
        {
            if (attackPercent <= 0 && magicPercent <= 0)
            {
                return 0;
            }

            long percents = ((long)attack * attackPercent * 100) + ((long)magicAttack * magicPercent * (100 + healDealt));
            return (int)math.clamp(percents * powerPercent / 1000000, StatRules.Point, int.MaxValue);
        }
    }
}
