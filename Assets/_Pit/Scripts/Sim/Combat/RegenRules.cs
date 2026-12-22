using Pit.Sim.Stats;
using Unity.Entities;

namespace Pit.Sim.Combat
{
    /// <summary>Singleton with when health and mana regenerate and how a change in hundredths of a point is applied.</summary>
    public struct RegenRules : IComponentData
    {
        private const int Hundredths = 100;

        /// <summary>Everyone regenerates at once, on the ticks divisible by this.</summary>
        public int IntervalTicks;

        /// <summary>A toggle skill that fell asleep without mana wakes when mana is back at this percent of the maximum.</summary>
        public int ToggleWakePercent;

        public bool IsRegenTick(uint tick)
        {
            return tick % (uint)IntervalTicks == 0;
        }

        /// <summary>The mana after gaining (or, below 0, losing) hundredths of a point; see the other overload.</summary>
        public Mana Change(Mana mana, int hundredths, int maxMana)
        {
            var (current, fraction) = Change(mana.Current, mana.Fraction, hundredths, maxMana);
            return new Mana { Current = current, Fraction = fraction };
        }

        /// <summary>
        /// Whole points and the hundredths on top of them after a change in hundredths, kept within 0…max; empty or full, the
        /// fraction is 0.
        /// </summary>
        public (int Current, int Fraction) Change(int current, int fraction, int hundredths, int max)
        {
            // In long: a huge maximum in hundredths is above int.MaxValue.
            long total = (long)current * Hundredths + fraction + hundredths;
            if (total <= 0)
            {
                return (0, 0);
            }

            return total >= (long)max * Hundredths ? (max, 0) : ((int)(total / Hundredths), (int)(total % Hundredths));
        }
    }
}
