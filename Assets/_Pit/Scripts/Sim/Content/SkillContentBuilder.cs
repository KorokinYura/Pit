#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using Pit.Sim.AI;
using Unity.Entities;

namespace Pit.Sim.Content
{
    /// <summary>
    /// Bakes the skills and the effects, and checks how other content uses them: a skill's weapon and armor
    /// requirements, a buff's chance and an enemy skill's reach.
    /// </summary>
    internal sealed class SkillContentBuilder
    {
        private readonly ContentKeys _keys;

        public SkillContentBuilder(ContentKeys keys)
        {
            _keys = keys;
        }

        public void BuildSkills(ref BlobBuilder builder, ref ContentBlob root, List<SkillDefinition> definitions, KnownIds ids)
        {
            var sorted = _keys.SortById(definitions, skill => skill.Key);
            var array = builder.Allocate(ref root.Skills, sorted.Count);
            for (int i = 0; i < sorted.Count; i++)
            {
                var definition = sorted[i];
                ref var entry = ref array[i];
                entry.Id = new ContentId(definition.Key);
                entry.Target = definition.Target;
                entry.Range = definition.Range;
                entry.CooldownTicks = definition.CooldownTicks;
                entry.DamagePercent = definition.DamagePercent;
                entry.MagicDamagePercent = definition.MagicDamagePercent;
                entry.Kind = definition.Kind;
                entry.ImpactTicks = definition.ImpactTicks;
                entry.EffectId = _keys.ResolveOptional(definition.Effect, ids.Effects, "effect", definition.Key);
                entry.EffectChancePermille = definition.EffectChancePermille;
                entry.HealPercent = definition.HealPercent;
                entry.HealAmount = definition.HealAmount;
                entry.IsPassive = definition.IsPassive;
                entry.InventorySlotBonus = definition.InventorySlotBonus;
                entry.AllowsDualWield = definition.AllowsDualWield;
                entry.Weapons = definition.Weapons;
                entry.Armors = definition.Armors;
                RejectBadRequirements(definition);
                var passiveModifiers = builder.Allocate(ref entry.PassiveModifiers, definition.PassiveModifiers.Count);
                for (int m = 0; m < definition.PassiveModifiers.Count; m++)
                {
                    // Tagged only with the skill, so they are rebuilt with the other permanent modifiers.
                    var modifier = definition.PassiveModifiers[m];
                    modifier.SourceSkillId = entry.Id;
                    modifier.SourceItemId = default;
                    modifier.SourceEffectId = default;
                    modifier.SourceSetId = default;
                    passiveModifiers[m] = modifier;
                }

                bool hasPassiveData = definition.PassiveModifiers.Count > 0 || definition.InventorySlotBonus != 0 || definition.AllowsDualWield;
                if (definition.InventorySlotBonus < 0 || (hasPassiveData && !definition.IsPassive))
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Skill '{definition.Key}': only a passive skill has passive modifiers, allows dual wield or has a non-negative inventory slot bonus.");
                }

                bool healsEnemy = definition.Heals && definition.Target == SkillTarget.Enemy;
                if (definition.HealPercent < 0 || definition.HealPercent > 100 || definition.HealAmount < 0 || healsEnemy)
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Skill '{definition.Key}' heals {definition.HealPercent}% + {definition.HealAmount}; the percent must be 0…100, the amount ≥ 0, and an Enemy skill heals nobody.");
                }

                // Damage is requested for every target, so a Self, Ally or Group skill with damage would hurt friends.
                bool damagesFriends = definition.Damages && definition.Target != SkillTarget.Enemy;
                bool negativeDamage = definition.DamagePercent < 0 || definition.MagicDamagePercent < 0;
                if (negativeDamage || !(definition.Range >= 0f) || definition.CooldownTicks < 0 || damagesFriends)
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Skill '{definition.Key}' needs DamagePercent, MagicDamagePercent, Range and CooldownTicks ≥ 0, and only an Enemy skill deals damage.");
                }

                // A Group skill reaches the members within its Range, so without one it would reach only its user.
                if (definition.Target == SkillTarget.Group && !(definition.Range > 0f))
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Skill '{definition.Key}': a Group skill needs Range > 0, the radius it reaches.");
                }

                bool passiveImpact = definition.IsPassive && definition.ImpactTicks != 0;
                if (definition.ImpactTicks < 0 || definition.ImpactTicks > ContentBlobBuilder.MaxImpactTicks || passiveImpact)
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Skill '{definition.Key}' has ImpactTicks {definition.ImpactTicks}; it must be 0…{ContentBlobBuilder.MaxImpactTicks}, and 0 for a passive skill.");
                }
            }
        }

        public void BuildEffects(ref BlobBuilder builder, ref ContentBlob root, List<EffectDefinition> definitions)
        {
            var sorted = _keys.SortById(definitions, effect => effect.Key);
            var array = builder.Allocate(ref root.Effects, sorted.Count);
            for (int i = 0; i < sorted.Count; i++)
            {
                var definition = sorted[i];
                if (definition.DurationTicks <= 0)
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Effect '{definition.Key}' must last at least one tick.");
                }

                ref var entry = ref array[i];
                entry.Id = new ContentId(definition.Key);
                entry.IsDebuff = definition.IsDebuff;
                entry.DurationTicks = definition.DurationTicks;
                entry.DamagePerSecond = definition.DamagePerSecond;
                var modifiers = builder.Allocate(ref entry.Modifiers, definition.Modifiers.Count);
                for (int m = 0; m < definition.Modifiers.Count; m++)
                {
                    // Modifiers applied by an effect are tagged only with it, so they can be removed when it expires.
                    var modifier = definition.Modifiers[m];
                    modifier.SourceEffectId = entry.Id;
                    modifier.SourceItemId = default;
                    modifier.SourceSkillId = default;
                    modifier.SourceSetId = default;
                    modifiers[m] = modifier;
                }
            }
        }

        /// <summary>
        /// A skill's requirements hold only known type bits (several mean "any of these"), and an armor type only on a
        /// passive: active skills are bound only to weapon types (Yura, 2026-12-21). A passive that changes slots
        /// (AllowsDualWield, InventorySlotBonus) takes none, so taking a weapon off never drops the off hand's weapon or
        /// shrinks a filled inventory.
        /// </summary>
        private void RejectBadRequirements(SkillDefinition definition)
        {
            bool hasUnknownBits = (definition.Weapons & ~ContentBlobBuilder.KnownWeaponTypes) != WeaponType.None || (definition.Armors & ~ContentBlobBuilder.KnownArmorTypes) != ArmorType.None;
            bool changesSlots = definition.AllowsDualWield || definition.InventorySlotBonus != 0;
            if (hasUnknownBits || (definition.Armors != ArmorType.None && !definition.IsPassive) || (IsBound(definition) && changesSlots))
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Skill '{definition.Key}' needs weapon types {definition.Weapons} and armor types {definition.Armors}; only known types, an armor type only on a passive skill, and none on a passive that allows dual wield or adds inventory slots.");
            }
        }

        /// <summary>Whether the skill needs any weapon or armor type.</summary>
        private bool IsBound(SkillDefinition skill)
        {
            return skill.Weapons != WeaponType.None || skill.Armors != ArmorType.None;
        }

        /// <summary>
        /// Skills used where no equipment is asked for take no requirement (M2 [builder]): a class's basic attack (a
        /// character can always swing), a consumable's use skill (a potion works in any hands), and an enemy's basic attack
        /// and skills (enemies hold nothing). An unknown key is left to the reference checks.
        /// </summary>
        public void RejectBoundAlwaysUsableSkills(ContentDefinitions definitions)
        {
            foreach (var characterClass in definitions.Classes)
            {
                RejectBound(definitions.Skills, characterClass.BasicAttackSkill, $"the basic attack of class '{characterClass.Key}'");
            }

            foreach (var item in definitions.Items)
            {
                RejectBound(definitions.Skills, item.UseSkill, $"the use skill of item '{item.Key}'");
            }

            foreach (var enemy in definitions.Enemies)
            {
                RejectBound(definitions.Skills, enemy.BasicAttackSkill, $"the basic attack of enemy '{enemy.Key}'");
                foreach (var skillKey in enemy.Skills)
                {
                    RejectBound(definitions.Skills, skillKey, $"a skill of enemy '{enemy.Key}'");
                }
            }
        }

        private void RejectBound(List<SkillDefinition> skills, string? skillKey, string use)
        {
            var skill = string.IsNullOrEmpty(skillKey) ? null : skills.Find(definition => definition.Key == skillKey);
            if (skill != null && IsBound(skill))
            {
                throw new ArgumentOutOfRangeException(nameof(skills), $"Skill '{skill.Key}' is {use}, so it takes no weapon or armor type; it has {skill.Weapons} and {skill.Armors}.");
            }
        }

        /// <summary>
        /// A buff always lands (only a debuff rolls its chance against debuff resist), so a skill whose effect is not a
        /// debuff (its EffectDefinition.IsDebuff, the flag the simulation reads) must carry EffectChancePermille 1000.
        /// Runs after the effects are resolved, so every effect key is known.
        /// </summary>
        public void RejectChancyBuffs(ContentDefinitions definitions)
        {
            foreach (var skill in definitions.Skills)
            {
                if (string.IsNullOrEmpty(skill.Effect) || skill.EffectChancePermille >= 1000)
                {
                    continue;
                }

                var effect = definitions.Effects.Find(definition => definition.Key == skill.Effect);
                if (!effect.IsDebuff)
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Skill '{skill.Key}': a buff's effect always applies; EffectChancePermille must be 1000.");
                }
            }
        }

        /// <summary>
        /// No enemy's basic attack or enemy-targeted skill may reach beyond <see cref="DecisionRules.MinSearchRadius"/>, so
        /// nothing hits a character from outside its search distance. Skipped without a search range (the default rules).
        /// Runs after the skills are resolved, so every key is known.
        /// </summary>
        public void RejectLongEnemyReach(ContentDefinitions definitions, DecisionRules decisions)
        {
            if (decisions.MinSearchRadius <= 0f)
            {
                return;
            }

            foreach (var enemy in definitions.Enemies)
            {
                RejectLongReach(enemy.Key, enemy.BasicAttackSkill, definitions.Skills, decisions.MinSearchRadius);
                foreach (var skillKey in enemy.Skills)
                {
                    RejectLongReach(enemy.Key, skillKey, definitions.Skills, decisions.MinSearchRadius);
                }
            }
        }

        private void RejectLongReach(string enemyKey, string skillKey, List<SkillDefinition> skills, float minSearchRadius)
        {
            var skill = skills.Find(definition => definition.Key == skillKey);
            if (skill.Target == SkillTarget.Enemy && skill.Range > minSearchRadius)
            {
                throw new ArgumentOutOfRangeException(nameof(skills), $"Enemy '{enemyKey}' uses '{skillKey}' with Range {skill.Range.ToString(CultureInfo.InvariantCulture)}, beyond MinSearchRadius {minSearchRadius.ToString(CultureInfo.InvariantCulture)}: it would hit characters from outside their search distance.");
            }
        }
    }
}
