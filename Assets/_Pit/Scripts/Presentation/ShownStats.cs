using System;
using Pit.Sim.Stats;

namespace Pit.Presentation
{
    /// <summary>A character's numbers as the player sees them: its final stats in whole points (<see cref="ShownPoints"/>) and its six base stats.</summary>
    public readonly struct ShownStats : IEquatable<ShownStats>
    {
        private readonly StatBlock _final;
        private readonly BaseStatBlock _base;

        /// <param name="final">As the simulation counts them, in hundredths of a point.</param>
        /// <param name="baseStats">After gear and effects, those the formulas use.</param>
        public ShownStats(in StatBlock final, in BaseStatBlock baseStats)
        {
            _final = default(ShownPoints).Stats(final);
            _base = baseStats;
        }

        /// <summary>Any stat, a base one or not.</summary>
        public int Get(StatType stat)
        {
            return _base.Holds(stat) ? _base.Get(stat) : _final.Get(stat);
        }

        public bool Equals(ShownStats other)
        {
            return _final.Equals(other._final) && _base.Equals(other._base);
        }

        public override bool Equals(object? obj)
        {
            return obj is ShownStats other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(_final, _base);
        }
    }
}
