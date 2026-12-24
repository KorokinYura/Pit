#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using Pit.Sim.AI;
using Pit.Sim.Stats;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Content
{
    /// <summary>
    /// Bakes the skills and the effects, and checks how other content uses them: a skill's weapon and armor
    /// requirements, a toggle's effect, a buff's chance, an upgrade and an enemy skill's reach.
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
                entry.MinRange = definition.MinRange;
                entry.Kind = definition.Kind;
                entry.ImpactTicks = definition.ImpactTicks;
                entry.HitCount = definition.HitCount;
                entry.HitIntervalTicks = definition.HitIntervalTicks;
                entry.ProjectileSpeed = definition.ProjectileSpeed;
                entry.AreaRadius = definition.AreaRadius;
                entry.ConeAngle = definition.ConeAngle;
                entry.MaxTargets = definition.MaxTargets;
                entry.EffectId = _keys.ResolveOptional(definition.Effect, ids.Effects, "effect", definition.Key);
                entry.EffectChancePermille = definition.EffectChancePermille;
                entry.IsBasicAttack = ids.BasicAttacks.Contains(entry.Id);
                entry.IsPassive = definition.IsPassive;
                entry.IsToggle = definition.IsToggle;
                entry.ToggleGroupId = string.IsNullOrEmpty(definition.ToggleGroup) ? default : new ContentId(definition.ToggleGroup);
                entry.InventorySlotBonus = definition.InventorySlotBonus;
                entry.AllowsDualWield = definition.AllowsDualWield;
                entry.UpgradedSkillId = _keys.ResolveOptional(definition.UpgradedSkill, ids.Skills, "skill", definition.Key);
                entry.ExtraHits = definition.ExtraHits;
                entry.ExtraAreaRadius = definition.ExtraAreaRadius;
                entry.PushDistance = definition.PushDistance;
                entry.ChargeSpeed = definition.ChargeSpeed;
                entry.Weapons = definition.Weapons;
                entry.Armors = definition.Armors;
                RejectBadRequirements(definition);
                bool hasPassiveData = definition.PassiveModifiers.Count > 0 || definition.InventorySlotBonus != 0 || definition.AllowsDualWield;
                if (definition.InventorySlotBonus < 0 || (hasPassiveData && !definition.IsPassive))
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Skill '{definition.Key}': only a passive skill has passive modifiers, allows dual wield or has a non-negative inventory slot bonus.");
                }

                var first = definition.FirstLevel;
                RejectBadLevelNumbers(definition.Key, first, 1, 1);
                RejectBadManaCost(definition, first, 1);
                if (first.Heals && definition.IsUsedOnEnemies)
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Skill '{definition.Key}' heals {definition.HealPercent}% + {definition.HealAmount} + {definition.HealMagicPercent}% of magic attack, but a skill used on enemies heals nobody.");
                }

                if (first.RestoresMana && (definition.IsPassive || definition.IsUsedOnEnemies))
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Skill '{definition.Key}' restores {definition.ManaPercent}% of max mana, but only an active Self, Ally or Group skill restores mana.");
                }

                RejectBadRevive(definition, first);

                // Damage is requested for every target, so a Self, Ally or Group skill with damage would hurt friends.
                bool damagesFriends = first.Damages && !definition.IsUsedOnEnemies;
                if (damagesFriends)
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Skill '{definition.Key}' deals damage, but only a skill used on enemies does.");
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

                RejectBadProjectileSpeed(definition);
                RejectBadArea(definition, entry.IsBasicAttack);
                RejectBadHits(definition, entry.IsBasicAttack);
                RejectBadPush(definition);
                RejectBadChargeSpeed(definition, entry.IsBasicAttack);
                RejectBadMinRange(definition, entry.IsBasicAttack);
                BuildLevels(ref builder, ref entry, definition, first, ids);
            }
        }

        /// <summary>
        /// A skill that raises a dead member (Plan 06 M7) is an active FallenAlly skill with a reach that does nothing else: no
        /// damage, heal, mana restore or effect. Its revive percent is above 0, and no other skill has one; the levels above are
        /// held to that by RejectChangedShape. A projectile, an area and more hits are refused as on any skill not used on enemies.
        /// </summary>
        private void RejectBadRevive(SkillDefinition definition, SkillLevelDefinition first)
        {
            if (definition.Target != SkillTarget.FallenAlly)
            {
                if (first.Revives)
                {
                    throw new ArgumentOutOfRangeException(nameof(definition), $"Skill '{definition.Key}' has RevivePercent {first.RevivePercent}, but only a FallenAlly skill raises anybody.");
                }

                return;
            }

            bool doesMore = first.Damages || first.Heals || first.RestoresMana || !string.IsNullOrEmpty(definition.Effect);
            if (!first.Revives || doesMore || !(definition.Range > 0f) || definition.IsPassive || definition.IsToggle)
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Skill '{definition.Key}' is a FallenAlly skill, so it needs RevivePercent 1…100 and Range > 0, and is no passive skill or toggle and has no damage, heal, mana restore or effect.");
            }
        }

        /// <summary>
        /// A projectile speed is finite and ≥ 0, and above 0 only on a skill that is used on an enemy: a projectile flies after
        /// the chosen target.
        /// </summary>
        private void RejectBadProjectileSpeed(SkillDefinition definition)
        {
            float speed = definition.ProjectileSpeed;
            bool isUsedOnEnemy = definition.Target == SkillTarget.Enemy && !definition.IsPassive && !definition.IsToggle;
            if (!float.IsFinite(speed) || speed < 0f || (speed > 0f && !isUsedOnEnemy))
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Skill '{definition.Key}' has ProjectileSpeed {speed.ToString(CultureInfo.InvariantCulture)}; it must be finite and ≥ 0, and 0 on a passive skill, a toggle and a skill whose Target is not Enemy.");
            }
        }

        /// <summary>
        /// An area radius is finite and ≥ 0, and above 0 only on a skill used on one enemy, around which it reaches; a cap
        /// needs an area to cap. A skill on every enemy around or in a cone reaches them within its Range, so it needs one, and
        /// a cone alone has an angle, a half circle at most. A basic attack has no area, and a passive is never used.
        /// </summary>
        private void RejectBadArea(SkillDefinition definition, bool isBasicAttack)
        {
            float radius = definition.AreaRadius;
            bool isUsed = !definition.IsPassive && !definition.IsToggle && !isBasicAttack;
            if (!float.IsFinite(radius) || radius < 0f || (radius > 0f && !(isUsed && definition.Target == SkillTarget.Enemy)))
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Skill '{definition.Key}' has AreaRadius {radius.ToString(CultureInfo.InvariantCulture)}; it must be finite and ≥ 0, and 0 on a passive skill, a toggle, a basic attack and a skill whose Target is not Enemy.");
            }

            if (definition.IsAreaFromUser && !(isUsed && definition.Range > 0f))
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Skill '{definition.Key}': an {definition.Target} skill needs Range > 0, the distance it hits within, and is no passive skill, toggle or basic attack.");
            }

            int angle = definition.ConeAngle;
            bool isConeAngle = angle >= ContentBlobBuilder.MinConeAngle && angle <= ContentBlobBuilder.MaxConeAngle;
            if (definition.Target == SkillTarget.EnemiesInCone ? !isConeAngle : angle != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Skill '{definition.Key}' has ConeAngle {angle}; it must be {ContentBlobBuilder.MinConeAngle}…{ContentBlobBuilder.MaxConeAngle} on an EnemiesInCone skill, and 0 on any other.");
            }

            if (definition.MaxTargets < 0 || (definition.MaxTargets > 0 && !definition.IsAreaFromUser && radius <= 0f))
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Skill '{definition.Key}' has MaxTargets {definition.MaxTargets}; it must be ≥ 0, and 0 on a skill without an area.");
            }
        }

        /// <summary>
        /// A use has 1…MaxHitCount hits, and more than one only on an active skill used on enemies that is nobody's basic
        /// attack; then there is time between them. A skill of one hit may have an interval too, for an upgrade's extra hits.
        /// </summary>
        private void RejectBadHits(SkillDefinition definition, bool isBasicAttack)
        {
            int count = definition.HitCount;
            bool canRepeat = definition.IsUsedOnEnemies && !definition.IsPassive && !definition.IsToggle && !isBasicAttack;
            if (count < 1 || count > ContentBlobBuilder.MaxHitCount || (count > 1 && !canRepeat))
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Skill '{definition.Key}' has HitCount {count}; it must be 1…{ContentBlobBuilder.MaxHitCount}, and 1 on a passive skill, a toggle, a basic attack and a skill not used on enemies.");
            }

            int interval = definition.HitIntervalTicks;
            if (interval < 0 || interval > ContentBlobBuilder.MaxImpactTicks || (count > 1 && interval == 0))
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Skill '{definition.Key}' has HitIntervalTicks {interval}; it must be 0…{ContentBlobBuilder.MaxImpactTicks}, and at least 1 with a HitCount above 1.");
            }
        }

        /// <summary>
        /// A push distance is finite and ≥ 0, and above 0 only on an active skill used on enemies that is no toggle: every hit
        /// pushes every target, and nobody pushes friends.
        /// </summary>
        private void RejectBadPush(SkillDefinition definition)
        {
            float distance = definition.PushDistance;
            bool canPush = definition.IsUsedOnEnemies && !definition.IsPassive && !definition.IsToggle;
            if (!float.IsFinite(distance) || distance < 0f || (distance > 0f && !canPush))
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Skill '{definition.Key}' has PushDistance {distance.ToString(CultureInfo.InvariantCulture)}; it must be finite and ≥ 0, and 0 on a passive skill, a toggle and a skill not used on enemies.");
            }
        }

        /// <summary>
        /// A charge speed is finite and ≥ 0, and above 0 only on an active skill with one blow at one chosen enemy that is no
        /// toggle and nobody's basic attack: its user runs to that one, and the blow is all that comes after.
        /// </summary>
        private void RejectBadChargeSpeed(SkillDefinition definition, bool isBasicAttack)
        {
            float speed = definition.ChargeSpeed;
            bool isOneBlow = definition.Target == SkillTarget.Enemy && definition.AreaRadius == 0f && definition.ProjectileSpeed == 0f && definition.HitCount == 1;
            bool canCharge = isOneBlow && !definition.IsPassive && !definition.IsToggle && !isBasicAttack;
            if (!float.IsFinite(speed) || speed < 0f || (speed > 0f && !canCharge))
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Skill '{definition.Key}' has ChargeSpeed {speed.ToString(CultureInfo.InvariantCulture)}; it must be finite and ≥ 0, and 0 on a passive skill, a toggle, a basic attack, a skill with an AreaRadius, a ProjectileSpeed or a HitCount above 1 and a skill whose Target is not Enemy.");
            }
        }

        /// <summary>
        /// A minimum range is finite and ≥ 0, and above 0 only on an active skill used on one chosen enemy that is no toggle and
        /// nobody's basic attack: nobody steps back, so whoever attacks with it would stand beside its target forever. That it is
        /// below every level's range RejectBadRange asks.
        /// </summary>
        private void RejectBadMinRange(SkillDefinition definition, bool isBasicAttack)
        {
            float minRange = definition.MinRange;
            bool isOnOneEnemy = definition.Target == SkillTarget.Enemy && !(definition.AreaRadius > 0f) && !definition.IsPassive && !definition.IsToggle && !isBasicAttack;
            if (!float.IsFinite(minRange) || minRange < 0f || (minRange > 0f && !isOnOneEnemy))
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Skill '{definition.Key}' has MinRange {minRange.ToString(CultureInfo.InvariantCulture)}; it must be finite and ≥ 0, and 0 on a passive skill, a toggle, a basic attack, a skill with an AreaRadius and a skill whose Target is not Enemy.");
            }
        }

        /// <summary>
        /// One check for every level, level 1 included: its range is never negative and lies above the skill's MinRange. A skill
        /// with an AreaRadius is aimed at a point, and its range counts from the user's center (SkillReach.FromCenterOf), so it
        /// holds the widest body a character may have: below that no point would ever be in reach, and a use would wait forever.
        /// </summary>
        /// <param name="range">The level's own (RangeOf).</param>
        private void RejectBadRange(SkillDefinition definition, float range, int level)
        {
            bool holdsBody = !(definition.AreaRadius > 0f) || range >= ContentBlobBuilder.MaxNarrowBodyRadius;
            bool isAboveMin = !(definition.MinRange > 0f) || range > definition.MinRange;
            if (!(range >= 0f) || !holdsBody || !isAboveMin)
            {
                string name = level == 1 ? $"'{definition.Key}'" : $"'{definition.Key}' level {level}";
                throw new ArgumentOutOfRangeException(nameof(definition), $"Skill {name} has Range {range.ToString(CultureInfo.InvariantCulture)}; it must be ≥ 0, above its MinRange {definition.MinRange.ToString(CultureInfo.InvariantCulture)}, and with an AreaRadius at least {ContentBlobBuilder.MaxNarrowBodyRadius.ToString(CultureInfo.InvariantCulture)}, since it counts from its user's center.");
            }
        }

        /// <summary>The range a level has: its own, or level 1's when it names none (0).</summary>
        private float RangeOf(SkillDefinition definition, SkillLevelDefinition level)
        {
            return level.Range == 0f ? definition.Range : level.Range;
        }

        /// <summary>
        /// Bakes level 1 from the skill's own fields (effect power 100, no needs: learning's are on the class), then each
        /// raise as the next level, checked against level 1's shape and the previous level's needs.
        /// </summary>
        private void BuildLevels(ref BlobBuilder builder, ref SkillBlob entry, SkillDefinition definition, SkillLevelDefinition first, KnownIds ids)
        {
            bool changesSlots = definition.AllowsDualWield || definition.InventorySlotBonus != 0;
            if (changesSlots && definition.Raises.Count > 0)
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Skill '{definition.Key}' allows dual wield or adds inventory slots, so it has one level and no raises.");
            }

            var levels = builder.Allocate(ref entry.Levels, 1 + definition.Raises.Count);
            RejectBadRange(definition, definition.Range, 1);
            BuildLevel(ref builder, ref levels[0], first, definition.Range, default, entry.Id);
            var previous = first;
            int previousLevel = 1;
            for (int r = 0; r < definition.Raises.Count; r++)
            {
                var raise = definition.Raises[r];
                int level = r + 2;
                float range = RangeOf(definition, raise);
                RejectBadRange(definition, range, level);
                RejectBadLevelNumbers(definition.Key, raise, level, previousLevel);
                RejectBadManaCost(definition, raise, level);
                RejectChangedShape(definition, first, raise, level);
                RejectUnchanged(definition, previous, raise, level);
                var bookId = _keys.ResolveOptional(raise.Book, ids.Items, "item", definition.Key);
                if (!bookId.IsNone && !ids.SkillBooks.Contains(bookId))
                {
                    throw new ArgumentOutOfRangeException(nameof(definition), $"Skill '{definition.Key}' level {level} needs '{raise.Book}', which is not a SkillBook.");
                }

                var needs = new SkillNeedsBlob { Level = raise.Level, GoldCost = raise.GoldCost, BookItemId = bookId };
                BuildLevel(ref builder, ref levels[r + 1], raise, range, needs, entry.Id);
                previous = raise;
                previousLevel = raise.Level;
            }
        }

        /// <summary>
        /// One check for every level, level 1 included: its needs and values are never negative, its heal (of max
        /// health), mana and revive percents are at most 100, and the character level it needs is at least the previous level's (level 1 needs
        /// none of its own: 1).
        /// </summary>
        private void RejectBadLevelNumbers(string skillKey, SkillLevelDefinition values, int level, int previousLevel)
        {
            bool badNeeds = values.Level < previousLevel || values.GoldCost < 0;
            bool badValues = values.CooldownTicks < 0 || values.DamagePercent < 0 || values.MagicDamagePercent < 0 || values.HealAmount < 0 || values.HealMagicPercent < 0 || values.EffectPowerPercent < 0;
            bool badShares = values.HealPercent < 0 || values.HealPercent > 100 || values.ManaPercent < 0 || values.ManaPercent > 100 || values.RevivePercent < 0 || values.RevivePercent > 100;
            if (badNeeds || badValues || badShares)
            {
                throw new ArgumentOutOfRangeException(nameof(values), $"Skill '{skillKey}' level {level} needs character level {values.Level} (at least the previous level's {previousLevel}) and gold {values.GoldCost}; its gold, cooldown, damage percents, flat heal, heal percent of magic attack and effect power must be ≥ 0, its other heal percent and its mana and revive percents 0…100.");
            }
        }

        /// <summary>
        /// One check for every level, level 1 included: its mana cost is never negative, and a passive has none, since nobody
        /// uses it. The cost may differ by level in any way (it is no part of the skill's shape).
        /// </summary>
        private void RejectBadManaCost(SkillDefinition definition, SkillLevelDefinition values, int level)
        {
            if (values.ManaCost < 0 || (definition.IsPassive && values.ManaCost != 0))
            {
                throw new ArgumentOutOfRangeException(nameof(values), $"Skill '{definition.Key}' level {level} costs {values.ManaCost} mana; a cost must be ≥ 0, and 0 on a passive skill.");
            }
        }

        /// <summary>
        /// Every level has level 1's shape (M3 [builder]): it damages, heals, restores mana, raises a dead member, applies the
        /// effect and has a cooldown on every level or on none (a skill without an effect keeps effect power 100), and a
        /// passive's modifiers name level 1's stats in its order.
        /// </summary>
        private void RejectChangedShape(SkillDefinition definition, SkillLevelDefinition first, SkillLevelDefinition raise, int level)
        {
            bool hasEffect = !string.IsNullOrEmpty(definition.Effect);
            bool effectChanged = hasEffect ? raise.EffectPowerPercent <= 0 : raise.EffectPowerPercent != 100;
            bool modifiersChanged = raise.PassiveModifiers.Count != first.PassiveModifiers.Count;
            for (int m = 0; !modifiersChanged && m < raise.PassiveModifiers.Count; m++)
            {
                modifiersChanged = raise.PassiveModifiers[m].Stat != first.PassiveModifiers[m].Stat;
            }

            bool cooldownChanged = (raise.CooldownTicks > 0) != (first.CooldownTicks > 0);
            bool resultChanged = raise.Damages != first.Damages || raise.Heals != first.Heals || raise.RestoresMana != first.RestoresMana || raise.Revives != first.Revives;
            if (resultChanged || effectChanged || cooldownChanged || modifiersChanged)
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Skill '{definition.Key}' level {level} changes the skill's shape: it must damage, heal, restore mana, raise a dead member, apply its effect (power above 0; 100 without an effect) and have a cooldown exactly as level 1 does, and its passive modifiers name level 1's stats in the same order.");
            }
        }

        /// <summary>
        /// A raise changes at least one value its tooltip shows against the level before it (M3 [builder]): the range in whole
        /// tenths, as the tooltip writes it (a passive and a Self skill show none), a damage percent, the heal, the mana restore,
        /// the revive percent, the effect's strength, the cooldown or a passive modifier's flat or percent part, so the tooltip's
        /// "Next level:" always lists something. The mana cost doesn't count (M4): a raise that only costs more or less gives
        /// nothing; a toggle's drain is a cost too.
        /// </summary>
        private void RejectUnchanged(SkillDefinition definition, SkillLevelDefinition previous, SkillLevelDefinition raise, int level)
        {
            bool hasReach = !definition.IsPassive && definition.Target != SkillTarget.Self;
            bool isChanged = (hasReach && math.round(RangeOf(definition, raise) * 10f) != math.round(RangeOf(definition, previous) * 10f))
                || raise.CooldownTicks != previous.CooldownTicks
                || raise.DamagePercent != previous.DamagePercent
                || raise.MagicDamagePercent != previous.MagicDamagePercent
                || raise.HealPercent != previous.HealPercent
                || raise.HealAmount != previous.HealAmount
                || raise.HealMagicPercent != previous.HealMagicPercent
                || raise.ManaPercent != previous.ManaPercent
                || raise.RevivePercent != previous.RevivePercent
                || raise.EffectPowerPercent != previous.EffectPowerPercent;
            // RejectChangedShape ran first: both lists name the same stats in the same order.
            for (int m = 0; !isChanged && m < raise.PassiveModifiers.Count; m++)
            {
                isChanged = raise.PassiveModifiers[m].Flat != previous.PassiveModifiers[m].Flat || raise.PassiveModifiers[m].Percent != previous.PassiveModifiers[m].Percent;
            }

            if (!isChanged)
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Skill '{definition.Key}' level {level} changes nothing against level {level - 1}: it must change the range, a damage percent, the heal, the mana restore, the revive percent, the effect power, the cooldown or a passive modifier.");
            }
        }

        private void BuildLevel(ref BlobBuilder builder, ref SkillLevelBlob level, SkillLevelDefinition definition, float range, SkillNeedsBlob needs, ContentId skillId)
        {
            level.Range = range;
            level.CooldownTicks = definition.CooldownTicks;
            level.ManaCost = definition.ManaCost;
            level.ManaDrain = definition.ManaDrain;
            level.DamagePercent = definition.DamagePercent;
            level.MagicDamagePercent = definition.MagicDamagePercent;
            level.HealPercent = definition.HealPercent;
            level.HealAmount = definition.HealAmount;
            level.HealMagicPercent = definition.HealMagicPercent;
            level.ManaPercent = definition.ManaPercent;
            level.RevivePercent = definition.RevivePercent;
            level.EffectPowerPercent = definition.EffectPowerPercent;
            level.Needs = needs;
            var modifiers = builder.Allocate(ref level.PassiveModifiers, definition.PassiveModifiers.Count);
            for (int m = 0; m < definition.PassiveModifiers.Count; m++)
            {
                // Tagged only with the skill, so they are rebuilt with the other permanent modifiers.
                var modifier = definition.PassiveModifiers[m];
                modifier.SourceSkillId = skillId;
                modifier.SourceItemId = default;
                modifier.SourceEffectId = default;
                modifier.SourceSetId = default;
                modifiers[m] = modifier;
            }
        }

        /// <summary>
        /// Effects with their exclusive group baked as the id of its name (none for an empty one); only a buff may have a
        /// group (Yura, 2026-12-21, Plan 06 M3) and only a debuff may taunt or stun, never both: a stunned enemy attacks
        /// nobody. A duration of 0 is an endless effect, whose use RejectBadToggles checks. Damage over time has an interval
        /// of at least a tick and a duration that is a multiple of it: its hits come by the clock (EffectRules.IsHitTick),
        /// and only so does every application make the same number of them.
        /// </summary>
        public void BuildEffects(ref BlobBuilder builder, ref ContentBlob root, List<EffectDefinition> definitions)
        {
            var sorted = _keys.SortById(definitions, effect => effect.Key);
            var array = builder.Allocate(ref root.Effects, sorted.Count);
            for (int i = 0; i < sorted.Count; i++)
            {
                var definition = sorted[i];
                if (definition.DurationTicks < 0)
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Effect '{definition.Key}' lasts {definition.DurationTicks} ticks; it must last at least one tick, or 0 for a toggle's endless effect.");
                }

                bool hasBadHits = definition.DamagePerHit > 0 && (definition.HitIntervalTicks < 1 || definition.DurationTicks % definition.HitIntervalTicks != 0);
                if (definition.DamagePerHit < 0 || hasBadHits)
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Effect '{definition.Key}' takes {definition.DamagePerHit} every {definition.HitIntervalTicks} ticks for {definition.DurationTicks}; the damage must be ≥ 0, and with damage the interval at least 1 and the duration a multiple of it.");
                }

                bool hasGroup = !string.IsNullOrEmpty(definition.ExclusiveGroup);
                if (hasGroup && definition.IsDebuff)
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Effect '{definition.Key}' is a debuff in the exclusive group '{definition.ExclusiveGroup}'; only buffs have groups.");
                }

                if (definition.IsTaunt && !definition.IsDebuff)
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Effect '{definition.Key}' is a taunt, so it must be a debuff: it turns an enemy.");
                }

                if (definition.IsStun && (!definition.IsDebuff || definition.IsTaunt))
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Effect '{definition.Key}' is a stun, so it must be a debuff and no taunt: a stunned unit attacks nobody.");
                }

                ref var entry = ref array[i];
                entry.Id = new ContentId(definition.Key);
                entry.IsDebuff = definition.IsDebuff;
                entry.DurationTicks = definition.DurationTicks;
                entry.DamagePerHit = definition.DamagePerHit;
                entry.HitIntervalTicks = definition.HitIntervalTicks;
                entry.IsTaunt = definition.IsTaunt;
                entry.IsStun = definition.IsStun;
                entry.GroupId = hasGroup ? new ContentId(definition.ExclusiveGroup) : default;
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
        /// A toggle (M4, [builder]) is an active Self skill with nothing a use would have: no damage, heal, mana restore, mana
        /// cost, cooldown or impact ticks. It works through its effect: an endless buff no other skill applies, without an
        /// exclusive group, so the effect ends only with its toggle. Its drain is ≥ 0 on every level. Any other skill has no
        /// toggle group and no drain, and any other effect ends by itself. Runs after the skills and effects are resolved, so
        /// every key is known.
        /// </summary>
        public void RejectBadToggles(ContentDefinitions definitions)
        {
            foreach (var skill in definitions.Skills)
            {
                if (skill.IsToggle)
                {
                    RejectBadToggle(skill, definitions);
                }
                else if (!string.IsNullOrEmpty(skill.ToggleGroup) || skill.ManaDrain != 0 || skill.Raises.Exists(raise => raise.ManaDrain != 0))
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Skill '{skill.Key}' is no toggle, so it has no toggle group and drains no mana.");
                }
            }

            foreach (var effect in definitions.Effects)
            {
                if (effect.DurationTicks == 0 && !definitions.Skills.Exists(skill => skill.IsToggle && skill.Effect == effect.Key))
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Effect '{effect.Key}' is no toggle's effect, so it must last at least one tick.");
                }
            }
        }

        private void RejectBadToggle(SkillDefinition toggle, ContentDefinitions definitions)
        {
            bool hasUse = toggle.Damages || toggle.Heals || toggle.RestoresMana || toggle.CooldownTicks != 0 || toggle.ImpactTicks != 0;
            bool hasCost = toggle.ManaCost != 0 || toggle.Raises.Exists(raise => raise.ManaCost != 0);
            if (toggle.IsPassive || toggle.Target != SkillTarget.Self || hasUse || hasCost)
            {
                throw new ArgumentOutOfRangeException(nameof(definitions), $"Skill '{toggle.Key}' is a toggle, so it must be active, with Target Self and without damage, heal, mana restore, mana cost, cooldown or impact ticks.");
            }

            if (toggle.ManaDrain < 0 || toggle.Raises.Exists(raise => raise.ManaDrain < 0))
            {
                throw new ArgumentOutOfRangeException(nameof(definitions), $"Skill '{toggle.Key}' drains a negative amount of mana on one of its levels; a drain must be ≥ 0.");
            }

            var effect = definitions.Effects.Find(definition => definition.Key == toggle.Effect);
            if (effect == null || effect.IsDebuff || effect.DurationTicks != 0 || !string.IsNullOrEmpty(effect.ExclusiveGroup))
            {
                throw new ArgumentOutOfRangeException(nameof(definitions), $"Skill '{toggle.Key}' is a toggle, so it needs an effect that is a buff, lasts 0 ticks (endless) and has no exclusive group; it has '{toggle.Effect}'.");
            }

            var other = definitions.Skills.Find(skill => skill != toggle && skill.Effect == toggle.Effect);
            if (other != null)
            {
                throw new ArgumentOutOfRangeException(nameof(definitions), $"Effect '{toggle.Effect}' belongs to the toggle '{toggle.Key}', so '{other.Key}' can't apply it too.");
            }
        }

        /// <summary>
        /// Skills used where no equipment is asked for, no level is kept and no mana is paid take no requirement (M2 [builder]),
        /// no raises (M3 [builder]) and no mana cost, and are no toggle, which nobody would switch there (M4): a class's basic
        /// attack (a character can always swing, and it keeps one level), an item's (M5: the bow that names it is in hand), a
        /// consumable's use skill (a potion works in any hands; its values are its level 1) and an enemy's basic attack and
        /// skills (enemies hold nothing, count as level 1 and have no mana). Of them only a consumable's may raise a dead member
        /// (M7): a basic attack is a blow, and an enemy has no group. None is a charge (M8): an enemy has no Charge, and a
        /// consumable's use is instant. An unknown key is left to the reference checks.
        /// </summary>
        public void RejectBadFixedSkills(ContentDefinitions definitions)
        {
            foreach (var characterClass in definitions.Classes)
            {
                RejectBadFixedSkill(definitions.Skills, characterClass.BasicAttackSkill, $"the basic attack of class '{characterClass.Key}'");
            }

            foreach (var item in definitions.Items)
            {
                RejectBadFixedSkill(definitions.Skills, item.UseSkill, $"the use skill of item '{item.Key}'", canRevive: true);
                RejectBadFixedSkill(definitions.Skills, item.BasicAttackSkill, $"the basic attack of item '{item.Key}'");
            }

            foreach (var enemy in definitions.Enemies)
            {
                RejectBadFixedSkill(definitions.Skills, enemy.BasicAttackSkill, $"the basic attack of enemy '{enemy.Key}'");
                foreach (var skillKey in enemy.Skills)
                {
                    RejectBadFixedSkill(definitions.Skills, skillKey, $"a skill of enemy '{enemy.Key}'");
                }
            }
        }

        /// <summary>
        /// An upgrade (Plan 06 M6) is a passive of one level that names the skill it upgrades and gives it extra hits, extra area
        /// or both, never less than nothing; any other skill gives neither. Runs after the skills are resolved, so every key is
        /// known.
        /// </summary>
        public void RejectBadUpgrades(ContentDefinitions definitions, KnownIds ids)
        {
            foreach (var skill in definitions.Skills)
            {
                bool givesAnything = skill.ExtraHits != 0 || skill.ExtraAreaRadius != 0f;
                if (string.IsNullOrEmpty(skill.UpgradedSkill))
                {
                    if (givesAnything)
                    {
                        throw new ArgumentOutOfRangeException(nameof(definitions), $"Skill '{skill.Key}' upgrades no skill, so it has no ExtraHits and no ExtraAreaRadius.");
                    }

                    continue;
                }

                bool badHits = skill.ExtraHits < 0 || skill.ExtraHits > ContentBlobBuilder.MaxHitCount;
                bool badArea = !float.IsFinite(skill.ExtraAreaRadius) || skill.ExtraAreaRadius < 0f;
                if (!skill.IsPassive || skill.Raises.Count > 0 || !givesAnything || badHits || badArea)
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Skill '{skill.Key}' upgrades '{skill.UpgradedSkill}' with ExtraHits {skill.ExtraHits} and ExtraAreaRadius {skill.ExtraAreaRadius.ToString(CultureInfo.InvariantCulture)}; an upgrade is a passive without raises, its hits are 0…{ContentBlobBuilder.MaxHitCount}, its area is finite and ≥ 0, and one of them is above 0.");
                }

                RejectBadUpgradedSkill(skill, definitions.Skills.Find(definition => definition.Key == skill.UpgradedSkill), definitions.Skills, ids);
            }
        }

        /// <summary>
        /// Only an active skill used on enemies that is no toggle and nobody's basic attack is upgraded: with extra hits only one
        /// that has a time between them, and with every upgrade it has it lands at most MaxHitCount; with extra area only one
        /// used on one enemy, since the size of an area from the user is the skill's Range. A charge ends in one blow at one enemy,
        /// so nothing upgrades it.
        /// </summary>
        private void RejectBadUpgradedSkill(SkillDefinition upgrade, SkillDefinition upgraded, List<SkillDefinition> skills, KnownIds ids)
        {
            if (!upgraded.IsUsedOnEnemies || upgraded.IsPassive || upgraded.IsToggle || ids.BasicAttacks.Contains(new ContentId(upgraded.Key)))
            {
                throw new ArgumentOutOfRangeException(nameof(upgrade), $"Skill '{upgrade.Key}' upgrades '{upgraded.Key}'; only an active skill used on enemies that is no toggle and nobody's basic attack has upgrades.");
            }

            if (upgraded.ChargeSpeed > 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(upgrade), $"Skill '{upgrade.Key}' upgrades '{upgraded.Key}', a charge (ChargeSpeed above 0), which strikes one enemy once.");
            }

            if (upgrade.ExtraHits > 0 && upgraded.HitIntervalTicks < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(upgrade), $"Skill '{upgrade.Key}' gives '{upgraded.Key}' extra hits, so that skill needs HitIntervalTicks of at least 1.");
            }

            if (upgrade.ExtraAreaRadius > 0f && upgraded.Target != SkillTarget.Enemy)
            {
                throw new ArgumentOutOfRangeException(nameof(upgrade), $"Skill '{upgrade.Key}' gives '{upgraded.Key}' extra area, but its Target is {upgraded.Target}; only an Enemy skill has an area around its target.");
            }

            long hits = upgraded.HitCount;
            foreach (var other in skills)
            {
                hits += other.UpgradedSkill == upgraded.Key ? other.ExtraHits : 0;
            }

            if (hits > ContentBlobBuilder.MaxHitCount)
            {
                throw new ArgumentOutOfRangeException(nameof(upgrade), $"Skill '{upgraded.Key}' lands {hits} hits with all its upgrades ('{upgrade.Key}' is one); at most {ContentBlobBuilder.MaxHitCount}.");
            }
        }

        /// <summary>
        /// A skill that is a basic attack of any class, enemy or item is nobody's ordinary skill (Plan 06 M5): no class starts
        /// with it or learns it and no enemy uses it as a skill, since the cooldown it shares and its crits are a basic
        /// attack's (SkillBlob.IsBasicAttack) in everyone's hands. A class may list its own among its skills, where it is
        /// skipped.
        /// </summary>
        public void RejectOrdinaryBasicAttacks(ContentDefinitions definitions, KnownIds ids)
        {
            foreach (var characterClass in definitions.Classes)
            {
                foreach (var skillKey in characterClass.Skills)
                {
                    if (skillKey != characterClass.BasicAttackSkill)
                    {
                        RejectBasicAttack(skillKey, $"a skill of class '{characterClass.Key}'", ids);
                    }
                }

                foreach (var learnable in characterClass.Learnable)
                {
                    RejectBasicAttack(learnable.Skill, $"a learnable skill of class '{characterClass.Key}'", ids);
                }
            }

            foreach (var enemy in definitions.Enemies)
            {
                foreach (var skillKey in enemy.Skills)
                {
                    RejectBasicAttack(skillKey, $"a skill of enemy '{enemy.Key}'", ids);
                }
            }
        }

        private void RejectBasicAttack(string skillKey, string use, KnownIds ids)
        {
            if (ids.BasicAttacks.Contains(new ContentId(skillKey)))
            {
                throw new ArgumentOutOfRangeException(nameof(skillKey), $"Skill '{skillKey}' is {use} and a class's, an enemy's or an item's basic attack; a basic attack is no ordinary skill.");
            }
        }

        /// <summary>
        /// A skill's level 2 needs a character level at least the one each class's Learnable entry for the skill needs (M3
        /// [builder]), so raising a skill never asks less than learning it did. Runs after the classes and the skills are
        /// resolved, so every key is known.
        /// </summary>
        public void RejectRaiseBelowLearning(ContentDefinitions definitions)
        {
            foreach (var characterClass in definitions.Classes)
            {
                foreach (var learnable in characterClass.Learnable)
                {
                    var skill = definitions.Skills.Find(definition => definition.Key == learnable.Skill);
                    if (skill.Raises.Count > 0 && skill.Raises[0].Level < learnable.Level)
                    {
                        throw new ArgumentOutOfRangeException(nameof(definitions), $"Skill '{skill.Key}' level 2 needs character level {skill.Raises[0].Level}, below the level {learnable.Level} class '{characterClass.Key}' learns it at (its Learnable entry).");
                    }
                }
            }
        }

        private void RejectBadFixedSkill(List<SkillDefinition> skills, string? skillKey, string use, bool canRevive = false)
        {
            var skill = string.IsNullOrEmpty(skillKey) ? null : skills.Find(definition => definition.Key == skillKey);
            if (skill != null && skill.IsToggle)
            {
                throw new ArgumentOutOfRangeException(nameof(skills), $"Skill '{skill.Key}' is {use}, so it can't be a toggle.");
            }

            if (skill != null && skill.ChargeSpeed > 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(skills), $"Skill '{skill.Key}' is {use}, so it can't charge: it has ChargeSpeed {skill.ChargeSpeed.ToString(CultureInfo.InvariantCulture)}.");
            }

            if (skill != null && skill.Target == SkillTarget.FallenAlly && !canRevive)
            {
                throw new ArgumentOutOfRangeException(nameof(skills), $"Skill '{skill.Key}' is {use}, so it can't raise a dead member: its Target is FallenAlly.");
            }

            if (skill != null && IsBound(skill))
            {
                throw new ArgumentOutOfRangeException(nameof(skills), $"Skill '{skill.Key}' is {use}, so it takes no weapon or armor type; it has {skill.Weapons} and {skill.Armors}.");
            }

            if (skill != null && skill.Raises.Count > 0)
            {
                throw new ArgumentOutOfRangeException(nameof(skills), $"Skill '{skill.Key}' is {use}, so it has one level; it has {skill.Raises.Count} raises.");
            }

            if (skill != null && skill.ManaCost != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(skills), $"Skill '{skill.Key}' is {use}, so it costs no mana; it costs {skill.ManaCost}.");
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
        /// A stun lands without a roll, so a skill that stuns must carry EffectChancePermille 1000: nothing would read another.
        /// Runs after the effects are resolved, so every effect key is known.
        /// </summary>
        public void RejectChancyStuns(ContentDefinitions definitions)
        {
            foreach (var skill in definitions.Skills)
            {
                if (skill.EffectChancePermille < 1000 && definitions.Effects.Exists(effect => effect.IsStun && effect.Key == skill.Effect))
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Skill '{skill.Key}': its effect '{skill.Effect}' is a stun, which always lands; EffectChancePermille must be 1000.");
                }
            }
        }

        /// <summary>
        /// No skill used on enemies has an effect that raises ShotRange, flat or percent: an enemy that shoots would reach
        /// farther than <see cref="RejectLongEnemyReach"/> checked. Runs after the effects are resolved, so every effect key is
        /// known.
        /// </summary>
        public void RejectRaisedEnemyShotRange(ContentDefinitions definitions)
        {
            foreach (var skill in definitions.Skills)
            {
                if (!skill.IsUsedOnEnemies || string.IsNullOrEmpty(skill.Effect))
                {
                    continue;
                }

                var effect = definitions.Effects.Find(definition => definition.Key == skill.Effect);
                if (effect.Modifiers.Exists(modifier => modifier.Stat == StatType.ShotRange && (modifier.Flat > 0 || modifier.Percent > 0)))
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Skill '{skill.Key}' is used on enemies and its effect '{effect.Key}' raises ShotRange: the enemy would shoot from beyond the reach the bake checks.");
                }
            }
        }

        /// <summary>
        /// Only a character's skill used on enemies taunts (EffectDefinition.IsTaunt): a character has no AI to turn, so a
        /// taunt on one would change nothing but its other modifiers. Runs after the effects are resolved, so every effect key
        /// is known.
        /// </summary>
        public void RejectBadTaunts(ContentDefinitions definitions)
        {
            foreach (var skill in definitions.Skills)
            {
                if (!skill.IsUsedOnEnemies && IsTaunting(skill, definitions.Effects))
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Skill '{skill.Key}' has target {skill.Target}, but its effect '{skill.Effect}' is a taunt; only a skill used on enemies taunts.");
                }
            }

            foreach (var enemy in definitions.Enemies)
            {
                var taunting = definitions.Skills.Find(skill => (skill.Key == enemy.BasicAttackSkill || enemy.Skills.Contains(skill.Key)) && IsTaunting(skill, definitions.Effects));
                if (taunting != null)
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Enemy '{enemy.Key}' uses '{taunting.Key}', whose effect '{taunting.Effect}' is a taunt; a character can't be taunted.");
                }
            }
        }

        private bool IsTaunting(SkillDefinition skill, List<EffectDefinition> effects)
        {
            return !string.IsNullOrEmpty(skill.Effect) && effects.Exists(effect => effect.Key == skill.Effect && effect.IsTaunt);
        }

        /// <summary>
        /// No enemy's basic attack or enemy-targeted skill may reach beyond <see cref="DecisionRules.MinSearchRadius"/>, so
        /// nothing hits a character from outside its search distance. It reads a skill's Range and AreaRadius alone, which
        /// holds because no enemy gets a ShotRange (UnitContentChecks.RejectBaseShotRange,
        /// <see cref="RejectRaisedEnemyShotRange"/>). Skipped without a search range (the default rules).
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
            // Range ends at the target's edge and the area starts at its center, so the target's body lies between the two. An
            // area from the user, a cone too, hits nobody whose edge is beyond its Range of the user's.
            float reach = skill.AreaRadius > 0f ? skill.Range + ContentBlobBuilder.MaxNarrowBodyRadius + skill.AreaRadius : skill.Range;
            if (skill.IsUsedOnEnemies && reach > minSearchRadius)
            {
                throw new ArgumentOutOfRangeException(nameof(skills), $"Enemy '{enemyKey}' uses '{skillKey}' with Range {skill.Range.ToString(CultureInfo.InvariantCulture)} and AreaRadius {skill.AreaRadius.ToString(CultureInfo.InvariantCulture)}, a reach of {reach.ToString(CultureInfo.InvariantCulture)}, beyond MinSearchRadius {minSearchRadius.ToString(CultureInfo.InvariantCulture)}: it would hit characters from outside their search distance.");
            }
        }
    }
}
