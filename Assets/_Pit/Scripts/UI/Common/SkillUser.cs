using System;
using Pit.Presentation;
using Pit.Sim.Content;
using Pit.Sim.Skills;
using Unity.Collections;

namespace Pit.UI.Common
{
    /// <summary>What a character brings to its skills, as their tooltips and names need it (<see cref="SkillUseCheck.UserOf"/>).</summary>
    public readonly struct SkillUser : IEquatable<SkillUser>
    {
        /// <summary>What it holds and wears, for the requirement lines.</summary>
        public readonly GearTypes Gear;
        /// <summary>Its final ShotRange, in tenths of a tile: on top of the range of every skill that flies.</summary>
        public readonly int ShotRange;
        // Only the skills some working upgrade adds to, 31 at most (SkillUseCheck.UserOf).
        private readonly FixedList512Bytes<UpgradedSkill> _upgraded;

        /// <param name="upgraded">Every skill the character's working upgrades add to, once each.</param>
        public SkillUser(GearTypes gear, int shotRange, in FixedList512Bytes<UpgradedSkill> upgraded)
        {
            Gear = gear;
            ShotRange = shotRange;
            _upgraded = upgraded;
        }

        /// <summary>What its working upgrades add to a skill, known or not; none for one they don't upgrade.</summary>
        public SkillBonus BonusOf(ContentId skill)
        {
            return Find(skill).Bonus;
        }

        /// <summary>
        /// What the interface calls a skill, known or not, for this character: the name its naming upgrade gives it, else the
        /// skill's own. The one place of that choice.
        /// </summary>
        public string NameOf(ContentId skill, ContentAssetIndex assets)
        {
            var namedBy = Find(skill).NamedBy;
            return namedBy.IsNone ? assets.SkillName(skill) : assets.UpgradedName(namedBy);
        }

        public bool Equals(SkillUser other)
        {
            return Gear.Equals(other.Gear) && ShotRange == other.ShotRange && _upgraded.Equals(other._upgraded);
        }

        public override bool Equals(object obj)
        {
            return obj is SkillUser other && Equals(other);
        }

        public override int GetHashCode()
        {
            return (((Gear.GetHashCode() * 397) ^ ShotRange) * 397) ^ _upgraded.GetHashCode();
        }

        /// <summary>The skill's entry; an empty one for a skill no working upgrade adds to.</summary>
        private UpgradedSkill Find(ContentId skill)
        {
            // By index: foreach copies the list.
            for (int i = 0; i < _upgraded.Length; i++)
            {
                if (_upgraded[i].Skill == skill)
                {
                    return _upgraded[i];
                }
            }

            return default;
        }
    }
}
