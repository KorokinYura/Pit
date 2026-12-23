using Pit.Sim.Stats;
using Unity.Entities;

namespace Pit.Sim.Effects
{
    /// <summary>Singleton with effect balance values and formulas.</summary>
    public struct EffectRules : IComponentData
    {
        /// <summary>DebuffResist at which a debuff lands half as often as its base chance.</summary>
        public int HalfChanceResist;

        /// <summary>
        /// Whether what goes by the second happens on this tick, for everyone at once: the drains of toggles.
        /// <paramref name="ticksPerSecond"/> is SimConfig.TicksPerSecond.
        /// </summary>
        public bool IsSecondTick(uint tick, int ticksPerSecond)
        {
            return tick % (uint)ticksPerSecond == 0;
        }

        /// <summary>
        /// Whether an effect's damage over time hits on this tick: every <paramref name="intervalTicks"/>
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
        /// An effect value (a modifier's flat or percent part, a hit of damage over time) at a strength of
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
    }
}
