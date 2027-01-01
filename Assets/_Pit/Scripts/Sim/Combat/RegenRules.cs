using Pit.Sim.Stats;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Combat
{
    /// <summary>
    /// Singleton with when health and mana regenerate, how a change in hundredths of a point is applied, and when a toggle's
    /// mana lasts.
    /// </summary>
    public struct RegenRules : IComponentData
    {
        /// <summary>Everyone regenerates at once, on the ticks divisible by this.</summary>
        public int IntervalTicks;

        /// <summary>A toggle skill that fell asleep without mana wakes when mana is back at this percent of the maximum.</summary>
        public int ToggleWakePercent;

        public bool IsRegenTick(uint tick)
        {
            return tick % (uint)IntervalTicks == 0;
        }

        /// <summary>Health after a regeneration step's hundredths, up to its maximum; above it, health is left as it is.</summary>
        public int Regain(int health, int hundredths, int maxHp)
        {
            return (int)math.min(math.max(health, maxHp), (long)health + hundredths);
        }

        /// <summary>The whole points health passed on its way up, in hundredths: 40.9 to 41.1 is one, 41.1 to 41.9 none.</summary>
        public int WholePointsGained(int from, int to)
        {
            return (to / StatRules.Point - from / StatRules.Point) * StatRules.Point;
        }

        /// <summary>
        /// The mana after gaining (or, below 0, losing) hundredths of a point, kept within 0…max; empty or full, its fraction
        /// is 0.
        /// </summary>
        public Mana Change(Mana mana, long hundredths, int maxMana)
        {
            // In long: a huge maximum in hundredths is above int.MaxValue.
            long total = (long)mana.Current * StatRules.Point + mana.Fraction + hundredths;
            if (total <= 0)
            {
                return default;
            }

            return total >= (long)maxMana * StatRules.Point
                ? new Mana { Current = maxMana }
                : new Mana { Current = (int)(total / StatRules.Point), Fraction = (int)(total % StatRules.Point) };
        }

        /// <summary>The mana after a use took whole points of it (a skill's ManaCost); its hundredths stay.</summary>
        public Mana Spend(Mana mana, int points, int maxMana)
        {
            return Change(mana, -(long)points * StatRules.Point, maxMana);
        }

        /// <summary>The mana after whole points of it came back at once (a skill's mana restore); its hundredths stay.</summary>
        public Mana Restore(Mana mana, int points, int maxMana)
        {
            return Change(mana, (long)points * StatRules.Point, maxMana);
        }

        /// <summary>
        /// Whether the mana is back at the share a sleeping toggle waits for, ToggleWakePercent of the maximum. At a share or a
        /// maximum of 0 it always is, so what wakes a toggle asks <see cref="CanPayDrain"/> too.
        /// </summary>
        public bool CanWakeToggle(Mana mana, int maxMana)
        {
            // In long: a huge maximum times a percent is above int.MaxValue.
            return (long)mana.Current * 100 >= (long)maxMana * ToggleWakePercent;
        }

        /// <summary>
        /// Whether all of a toggle's drain, or the sum of several (so in long), in hundredths of a point, is there.
        /// </summary>
        public bool CanPayDrain(Mana mana, long hundredths)
        {
            return (long)mana.Current * StatRules.Point + mana.Fraction >= hundredths;
        }

        /// <summary>Takes a toggle's drain when all of it is there; else returns false and takes nothing.</summary>
        public bool TryDrain(ref Mana mana, int hundredths, int maxMana)
        {
            if (!CanPayDrain(mana, hundredths))
            {
                return false;
            }

            mana = Change(mana, -(long)hundredths, maxMana);
            return true;
        }
    }
}
