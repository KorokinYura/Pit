using System;
using Pit.Sim.Content;

namespace Pit.Sim.Skills
{
    /// <summary>What a character holds and wears, as skill requirements read it (SkillRequirements.GearOf).</summary>
    public struct GearTypes : IEquatable<GearTypes>
    {
        /// <summary>The weapon types of both hands, or'ed (a shield counts as its type).</summary>
        public WeaponType Held;
        /// <summary>The body armor's type; the other pieces' types don't count (Yura, 2026-12-20).</summary>
        public ArmorType Worn;

        public bool Equals(GearTypes other)
        {
            return Held == other.Held && Worn == other.Worn;
        }

        public override bool Equals(object obj)
        {
            return obj is GearTypes other && Equals(other);
        }

        public override int GetHashCode()
        {
            return ((int)Held * 397) ^ (int)Worn;
        }
    }
}
