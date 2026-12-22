using System;
using Pit.Sim.Physics;

namespace Pit.Sim.AI
{
    /// <summary>An enemy a character on autobattle may go for (AutobattleTargets), ordered as <see cref="SensedUnit"/> is.</summary>
    public struct TargetCandidate : IComparable<TargetCandidate>
    {
        public SensedUnit Enemy;
        /// <summary>
        /// Too far from the character or its leader to go for, or dropped as unreachable, but within basic attack range: a
        /// target only while the character can attack it from where it stands, never one to walk to.
        /// </summary>
        public bool OnlyFromHere;

        public int CompareTo(TargetCandidate other)
        {
            return Enemy.CompareTo(other.Enemy);
        }
    }
}
