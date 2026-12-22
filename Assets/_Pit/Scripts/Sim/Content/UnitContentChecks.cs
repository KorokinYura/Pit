#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using Pit.Sim.Stats;

namespace Pit.Sim.Content
{
    /// <summary>
    /// The bake checks a class and an enemy share: their stats, their body and the skills they list.
    /// </summary>
    internal sealed class UnitContentChecks
    {
        /// <summary>A passive skill is never used, so it can't be a basic attack or a skill a unit uses.</summary>
        public void RejectPassive(string basicAttackKey, List<string> skillKeys, KnownIds ids, string ownerKey)
        {
            if (ids.PassiveSkills.Contains(new ContentId(basicAttackKey)) || skillKeys.Exists(key => ids.PassiveSkills.Contains(new ContentId(key))))
            {
                throw new ArgumentOutOfRangeException(nameof(skillKeys), $"'{ownerKey}' lists a passive skill as a basic attack or a skill; passive skills are only learned.");
            }
        }

        /// <summary>
        /// Crit chances are permille (0…1000); a pair with a chance needs a power of at least 100, since an enemy hits
        /// with its raw stats on the tick it spawns. A pair without a chance may leave its power at 0.
        /// </summary>
        public void RejectBadCritStats(in StatBlock stats, string key)
        {
            bool isValid = IsCritPair(stats.BasicCritChance, stats.BasicCritPower)
                && IsCritPair(stats.PhysicalCritChance, stats.PhysicalCritPower)
                && IsCritPair(stats.MagicCritChance, stats.MagicCritPower);
            if (!isValid)
            {
                throw new ArgumentOutOfRangeException(nameof(stats), $"'{key}' has a crit chance outside 0…{StatRules.MaxCritChance}, a negative crit power, or a crit chance with a power below {StatRules.MinCritPower}.");
            }
        }

        private bool IsCritPair(int chance, int power)
        {
            bool isChance = chance >= 0 && chance <= StatRules.MaxCritChance;
            return isChance && power >= 0 && (chance == 0 || power >= StatRules.MinCritPower);
        }

        /// <summary>
        /// A unit needs MaxHp, AttackSpeed, CastSpeed and MoveSpeed of at least 1 (an enemy acts with its raw stats on the tick
        /// it spawns, and attack speed divides the cooldown) and a radius above 0 and below its kind's limit.
        /// </summary>
        public void RejectBadBody(in StatBlock stats, float bodyRadius, float maxBodyRadius, string key)
        {
            if (stats.MaxHp < 1 || stats.AttackSpeed < 1 || stats.CastSpeed < 1 || stats.MoveSpeed < 1 || !(bodyRadius > 0f && bodyRadius < maxBodyRadius))
            {
                throw new ArgumentOutOfRangeException(nameof(stats), $"'{key}' needs MaxHp, AttackSpeed, CastSpeed and MoveSpeed ≥ 1 and a BodyRadius above 0 and below {maxBodyRadius.ToString(CultureInfo.InvariantCulture)}.");
            }
        }
    }
}
