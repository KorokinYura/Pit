using System;
using Pit.Sim.Skills;

namespace Pit.UI.Common
{
    /// <summary>What a character brings to its skills, as their tooltips need it (<see cref="SkillUseCheck.UserOf"/>).</summary>
    public readonly struct SkillUser : IEquatable<SkillUser>
    {
        /// <summary>What it holds and wears, for the requirement lines.</summary>
        public readonly GearTypes Gear;
        /// <summary>Its final ShotRange, in tenths of a tile: on top of the range of every skill that flies.</summary>
        public readonly int ShotRange;

        public SkillUser(GearTypes gear, int shotRange)
        {
            Gear = gear;
            ShotRange = shotRange;
        }

        public bool Equals(SkillUser other)
        {
            return Gear.Equals(other.Gear) && ShotRange == other.ShotRange;
        }

        public override bool Equals(object obj)
        {
            return obj is SkillUser other && Equals(other);
        }

        public override int GetHashCode()
        {
            return (Gear.GetHashCode() * 397) ^ ShotRange;
        }
    }
}
