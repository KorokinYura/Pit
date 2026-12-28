using System;
using Pit.Sim.Content;

namespace Pit.Sim.Skills
{
    /// <summary>What the working upgrades of a skill add to a use of it; nothing by default.</summary>
    public struct SkillBonus : IEquatable<SkillBonus>
    {
        /// <summary>Hits on top of the skill's HitCount.</summary>
        public int Hits;
        /// <summary>Tiles on top of the skill's AreaRadius.</summary>
        public float AreaRadius;
        /// <summary>The upgrade whose ExtraEffect each hit applies too (one of a skill's at most); none for no effect.</summary>
        public ContentId EffectUpgradeId;

        public bool IsNone => Equals(default);

        public bool Equals(SkillBonus other)
        {
            return Hits == other.Hits && AreaRadius.Equals(other.AreaRadius) && EffectUpgradeId == other.EffectUpgradeId;
        }

        public override bool Equals(object obj)
        {
            return obj is SkillBonus other && Equals(other);
        }

        public override int GetHashCode()
        {
            return (((Hits * 397) ^ AreaRadius.GetHashCode()) * 397) ^ EffectUpgradeId.GetHashCode();
        }
    }
}
