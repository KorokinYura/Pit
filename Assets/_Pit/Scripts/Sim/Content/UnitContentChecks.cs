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
        /// Crit chances are permille (0…1000); a pair with a chance needs a power of at least 100: StatRules would raise a lower
        /// one, so it would say what no crit does. A pair without a chance may leave its power at 0.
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

        /// <summary>
        /// A regeneration is a share of the maximum (the config's) plus modifiers, so one on a class or an enemy
        /// would be read by nothing.
        /// </summary>
        public void RejectBaseRegeneration(in StatBlock stats, string key)
        {
            if (stats.HpRegen != 0 || stats.ManaRegen != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(stats), $"'{key}' has a base regeneration (HpRegen or ManaRegen); it comes from the config's share of the maximum and from modifiers only.");
            }
        }

        /// <summary>
        /// The stats that come from modifiers only. ShotRange: a class shoots as far as its weapon's skill says, and an enemy's
        /// reach is checked at the bake on its skills' Range and AreaRadius alone (SkillContentBuilder.RejectLongEnemyReach), so
        /// no skill used on enemies may raise it either (EffectContentBuilder.RejectRaisedEnemyShotRange). DamageDealt: how hard
        /// a class or an enemy hits by itself is its attack. ShotMagic: a shot's own magic part is its skill's MagicDamagePercent.
        /// HealDealt: how much a class or an enemy heals by itself is its magic attack.
        /// </summary>
        public void RejectModifierOnlyStats(in StatBlock stats, string key)
        {
            if (stats.ShotRange != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(stats), $"'{key}' has a base ShotRange of {stats.ShotRange}; it comes from modifiers only, on top of a shot's Range.");
            }

            if (stats.DamageDealt != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(stats), $"'{key}' has a base DamageDealt of {stats.DamageDealt}; it comes from modifiers only, on top of a hit's damage.");
            }

            if (stats.ShotMagic != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(stats), $"'{key}' has a base ShotMagic of {stats.ShotMagic}; it comes from modifiers only, on top of a shot's MagicDamagePercent.");
            }

            if (stats.HealDealt != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(stats), $"'{key}' has a base HealDealt of {stats.HealDealt}; it comes from modifiers only, on top of a heal's part from magic attack.");
            }
        }

        /// <summary>A class blocks by the shield it holds: a block of its own would stay without one.</summary>
        public void RejectBaseBlock(in StatBlock stats, string key)
        {
            if (stats.BlockChance != 0 || stats.BlockDefense != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(stats), $"Class '{key}' has a base BlockChance ({stats.BlockChance}) or BlockDefense ({stats.BlockDefense}); a shield gives both.");
            }
        }

        /// <summary>An enemy wears no shield, so its own stats say whether it blocks: a chance in permille, which the config's MaxBlockChance
        /// still caps in play (StatRules.Combine), and a defense, or neither.</summary>
        public void RejectBadEnemyBlock(in StatBlock stats, string key)
        {
            bool isChance = stats.BlockChance >= 0 && stats.BlockChance <= 1000;
            if (!isChance || stats.BlockDefense < 0 || (stats.BlockChance > 0) != (stats.BlockDefense > 0))
            {
                throw new ArgumentOutOfRangeException(nameof(stats), $"Enemy '{key}' has a BlockChance of {stats.BlockChance} and a BlockDefense of {stats.BlockDefense}; it has both above 0, the chance at most 1000 (the config's MaxBlockChance still caps it), or neither.");
            }
        }

        /// <summary>
        /// An enemy's Resistance is within the bounds StatRules keeps it to, so the asset says what the enemy has.
        /// </summary>
        public void RejectBadEnemyResistance(in StatBlock stats, string key)
        {
            if (stats.Resistance < 0 || stats.Resistance > StatRules.MaxResistance)
            {
                throw new ArgumentOutOfRangeException(nameof(stats), $"'{key}' has a Resistance of {stats.Resistance}; it is a percent, 0 to {StatRules.MaxResistance}.");
            }
        }

        /// <summary>
        /// A hit is divided by the defense (CombatRules.CalculateDamage), so a class or an enemy without one of its own would take
        /// it as from a defense of 1: many times the attack.
        /// </summary>
        public void RejectMissingDefense(in StatBlock stats, string key)
        {
            if (stats.Defense < 1 || stats.MagicDefense < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(stats), $"'{key}' needs a Defense ({stats.Defense}) and a MagicDefense ({stats.MagicDefense}) of at least 1: a hit is divided by them.");
            }
        }

        /// <summary>For a class's stats and for its growth per level, which could take the maximum below 0 on some level.</summary>
        public void RejectNegativeMana(in StatBlock stats, string key)
        {
            if (stats.MaxMana < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(stats), $"'{key}' needs MaxMana ≥ 0, at the start and per level, not {stats.MaxMana}.");
            }
        }

        /// <summary>An enemy has no mana (UnitFactory), so its MaxMana would be read by nothing.</summary>
        public void RejectEnemyMana(in StatBlock stats, string key)
        {
            if (stats.MaxMana != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(stats), $"'{key}' has MaxMana {stats.MaxMana}, but enemies have no mana.");
            }
        }

        private bool IsCritPair(int chance, int power)
        {
            bool isChance = chance >= 0 && chance <= StatRules.MaxCritChance;
            return isChance && power >= 0 && (chance == 0 || power >= StatRules.MinCritPower);
        }

        /// <summary>
        /// A unit needs MaxHp, AttackSpeed, CastSpeed and MoveSpeed of at least 1 (StatRules would raise what is below, so the
        /// asset would say what no unit has) and a radius above 0 and below its kind's limit.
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
