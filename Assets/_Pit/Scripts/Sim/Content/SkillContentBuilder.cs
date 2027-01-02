#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Items;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Content
{
    /// <summary>
    /// Bakes the skills and checks how other content uses them: a skill's weapon and armor requirements, a toggle's
    /// effect, an upgrade and an enemy skill's reach.
    /// </summary>
    internal sealed class SkillContentBuilder
    {
        private readonly ContentKeys _keys;
        private readonly BlockContentChecks _blocks;

        public SkillContentBuilder(ContentKeys keys, BlockContentChecks blocks)
        {
            _keys = keys;
            _blocks = blocks;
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
                entry.NeedsLine = definition.ProjectileSpeed > 0f || definition.NeedsClearLine;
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
                entry.PairedWeapons = definition.PairedWeapons;
                entry.ShieldBeside = definition.ShieldBeside;
                entry.NeedsPair = definition.NeedsPair;
                entry.ParryChancePermille = definition.ParryChancePermille;
                entry.CounterChancePermille = definition.CounterChancePermille;
                entry.UpgradedSkillId = _keys.ResolveOptional(definition.UpgradedSkill, ids.Skills, "skill", definition.Key);
                entry.ExtraHits = definition.ExtraHits;
                entry.ExtraAreaRadius = definition.ExtraAreaRadius;
                entry.ExtraEffectId = _keys.ResolveOptional(definition.ExtraEffect, ids.Effects, "effect", definition.Key);
                entry.StrikesWhoComesNear = definition.StrikesWhoComesNear;
                entry.SkipsItsKnowers = definition.SkipsItsKnowers;
                entry.LeastInNeed = definition.LeastInNeed;
                entry.PushDistance = definition.PushDistance;
                entry.ChargeSpeed = definition.ChargeSpeed;
                entry.PicksFarthest = definition.PicksFarthest;
                entry.SummonedEnemyId = _keys.ResolveOptional(definition.Summon, ids.Enemies, "enemy", definition.Key);
                entry.SummonCount = definition.SummonCount;
                entry.SummonMinDistance = definition.SummonMinDistance;
                entry.SummonMaxDistance = definition.SummonMaxDistance;
                var triggers = builder.Allocate(ref entry.HealthTriggers, definition.HealthTriggers.Count);
                for (int t = 0; t < triggers.Length; t++)
                {
                    triggers[t] = definition.HealthTriggers[t];
                }

                entry.Weapons = definition.Weapons;
                entry.Armors = definition.Armors;
                RejectBadRequirements(definition);
                RejectBadHandTypes(definition);
                RejectBadParry(definition);
                bool hasPassiveData = definition.PassiveModifiers.Count > 0 || ChangesSlots(definition);
                if (definition.InventorySlotBonus < 0 || (hasPassiveData && !definition.IsPassive))
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Skill '{definition.Key}': only a passive skill has passive modifiers, PairedWeapons, ShieldBeside or a non-negative InventorySlotBonus.");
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
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Skill '{definition.Key}' restores {definition.ManaPercent}% of max mana + {definition.ManaAmount}, but only an active Self, Ally or Group skill restores mana.");
                }

                RejectBadRevive(definition, first);
                RejectBadNeed(definition, first);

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
                RejectBadClearLine(definition);
                RejectBadArea(definition, entry.IsBasicAttack);
                RejectBadHits(definition, entry.IsBasicAttack);
                RejectBadPush(definition);
                RejectBadChargeSpeed(definition, entry.IsBasicAttack);
                RejectBadMinRange(definition, entry.IsBasicAttack);
                RejectBadPicksFarthest(definition, entry.IsBasicAttack);
                RejectBadSummon(definition, first, entry.IsBasicAttack);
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
        /// Only an active Ally skill passes over those who know it. Autobattle waits for at least one in need, and for more only with an
        /// active Group skill that heals: whoever else a skill is wanted by, one is enough.
        /// </summary>
        private void RejectBadNeed(SkillDefinition definition, SkillLevelDefinition first)
        {
            if (definition.SkipsItsKnowers && (definition.Target != SkillTarget.Ally || definition.IsPassive))
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Skill '{definition.Key}' has SkipsItsKnowers, but only an active Ally skill may have it.");
            }

            bool healsGroup = definition.Target == SkillTarget.Group && first.Heals && !definition.IsPassive;
            if (definition.LeastInNeed < 1 || (definition.LeastInNeed > 1 && !healsGroup))
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Skill '{definition.Key}' has LeastInNeed {definition.LeastInNeed}; it must be at least 1, and 1 on any skill but an active Group skill that heals.");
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
        /// Only an active skill used on an enemy that is no toggle asks for a clear line, and only where that adds something: a shot
        /// needs one anyway, and a charge a way for its whole body.
        /// </summary>
        private void RejectBadClearLine(SkillDefinition definition)
        {
            bool isUsedOnEnemy = definition.Target == SkillTarget.Enemy && !definition.IsPassive && !definition.IsToggle;
            bool hasOwnRule = definition.ProjectileSpeed > 0f || definition.ChargeSpeed > 0f;
            if (definition.NeedsClearLine && (!isUsedOnEnemy || hasOwnRule))
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Skill '{definition.Key}' has NeedsClearLine; it does nothing on a passive skill, a toggle, a skill whose Target isn't Enemy, a shot (it always needs the line) and a charge (its body needs the way).");
            }
        }

        /// <summary>
        /// An area radius is finite and ≥ 0, and above 0 only on a skill used on one enemy, around which it reaches; a cap
        /// needs an area to cap. A skill on every enemy around or in a cone reaches them within its Range, so it needs one, and
        /// a cone alone has an angle, a half circle at most. A basic attack has no area, and a passive is never used. Only a
        /// skill on every enemy around its user is for whoever comes near.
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

            if (definition.StrikesWhoComesNear && definition.Target != SkillTarget.EnemiesAround)
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Skill '{definition.Key}' has target {definition.Target}, so it can't be for whoever comes near (StrikesWhoComesNear); only an EnemiesAround skill is.");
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
        /// Only an active skill at one enemy that is no toggle and nobody's basic attack picks the farthest. That only enemies use it
        /// RejectEnemySkill asks.
        /// </summary>
        private void RejectBadPicksFarthest(SkillDefinition definition, bool isBasicAttack)
        {
            bool isOnOneEnemy = definition.Target == SkillTarget.Enemy && definition.AreaRadius == 0f && !definition.IsPassive && !definition.IsToggle && !isBasicAttack;
            if (definition.PicksFarthest && !isOnOneEnemy)
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Skill '{definition.Key}' has PicksFarthest; a passive skill, a toggle, a basic attack, a skill with an AreaRadius and a skill whose Target is not Enemy may not have it.");
            }
        }

        /// <summary>
        /// A call has it all: whom it calls, how many, how far away and at which shares of its user's health, each below the one before; any other
        /// skill has none of them. It is an active Self skill that is no toggle and nobody's basic attack and does nothing else. Who
        /// may use it and whom it may call the enemies' checks ask (EnemyContentBuilder).
        /// </summary>
        private void RejectBadSummon(SkillDefinition definition, SkillLevelDefinition first, bool isBasicAttack)
        {
            var triggers = definition.HealthTriggers;
            if (string.IsNullOrEmpty(definition.Summon) && definition.SummonCount == 0 && definition.SummonMinDistance == 0f && definition.SummonMaxDistance == 0f && triggers.Count == 0)
            {
                return;
            }

            bool isCount = definition.SummonCount >= 1 && definition.SummonCount <= ContentBlobBuilder.MaxSummonCount;
            bool areDistances = definition.SummonMinDistance >= 0f && definition.SummonMinDistance <= definition.SummonMaxDistance && definition.SummonMaxDistance > 0f && float.IsFinite(definition.SummonMaxDistance);
            bool areTriggers = triggers.Count >= 1 && triggers.Count <= ContentBlobBuilder.MaxHealthTriggers;
            for (int i = 0; i < triggers.Count; i++)
            {
                areTriggers &= triggers[i] >= 1 && triggers[i] <= 99 && (i == 0 || triggers[i] < triggers[i - 1]);
            }

            if (string.IsNullOrEmpty(definition.Summon) || !isCount || !areDistances || !areTriggers)
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Skill '{definition.Key}' has Summon '{definition.Summon}', SummonCount {definition.SummonCount}, SummonMinDistance {definition.SummonMinDistance.ToString(CultureInfo.InvariantCulture)}, SummonMaxDistance {definition.SummonMaxDistance.ToString(CultureInfo.InvariantCulture)} and HealthTriggers ({string.Join(", ", triggers)}); they come only together, with 1…{ContentBlobBuilder.MaxSummonCount} enemies, 0 ≤ nearest ≤ farthest distance with a finite farthest above 0, and 1…{ContentBlobBuilder.MaxHealthTriggers} percents of 1…99, each below the one before.");
            }

            bool doesMore = first.Damages || first.Heals || first.RestoresMana || !string.IsNullOrEmpty(definition.Effect);
            if (definition.Target != SkillTarget.Self || definition.IsPassive || definition.IsToggle || isBasicAttack || doesMore)
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Skill '{definition.Key}' calls '{definition.Summon}', so it is an active skill with Target Self that is no toggle or basic attack and has no damage, heal, mana restore or effect.");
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
            if (ChangesSlots(definition) && definition.Raises.Count > 0)
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Skill '{definition.Key}' has PairedWeapons, ShieldBeside or an InventorySlotBonus, so it has one level and no raises.");
            }

            var levels = builder.Allocate(ref entry.Levels, 1 + definition.Raises.Count);
            RejectBadRange(definition, definition.Range, 1);
            _blocks.RejectBadModifiers(first.PassiveModifiers, $"Skill '{definition.Key}'");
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
                _blocks.RejectBadModifiers(raise.PassiveModifiers, $"Skill '{definition.Key}' level {level}");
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
            bool badValues = values.CooldownTicks < 0 || values.DamagePercent < 0 || values.MagicDamagePercent < 0 || values.HealAmount < 0 || values.HealAmount > int.MaxValue / StatRules.Point || values.HealMagicPercent < 0 || values.ManaAmount < 0 || values.EffectPowerPercent < 0 || values.EffectPowerPercent > ActiveEffect.MaxStrength;
            bool badShares = values.HealPercent < 0 || values.HealPercent > 100 || values.ManaPercent < 0 || values.ManaPercent > 100 || values.RevivePercent < 0 || values.RevivePercent > 100;
            if (badNeeds || badValues || badShares)
            {
                throw new ArgumentOutOfRangeException(nameof(values), $"Skill '{skillKey}' level {level} needs character level {values.Level} (at least the previous level's {previousLevel}) and gold {values.GoldCost}; its gold, cooldown, damage percents, flat heal, heal percent of magic attack, flat mana and effect power must be ≥ 0, the flat heal at most {int.MaxValue / StatRules.Point}, the power at most {ActiveEffect.MaxStrength}, its other heal percent and its mana and revive percents 0…100.");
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
        /// the revive percent, the effect's strength, the cooldown or a passive modifier's flat or percent part, so nobody
        /// pays for nothing. The mana cost doesn't count (M4): a raise that only costs more or less gives nothing; a toggle's
        /// drain is a cost too.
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
                || raise.ManaAmount != previous.ManaAmount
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
            level.HealAmount = definition.HealAmount * StatRules.Point;
            level.HealMagicPercent = definition.HealMagicPercent;
            level.ManaPercent = definition.ManaPercent;
            level.ManaAmount = definition.ManaAmount;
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
        /// A skill's requirements hold only known type bits (several mean "any of these"), and an armor type only on a
        /// passive: active skills are bound only to weapon types (Yura, 2026-12-21). A passive that changes slots
        /// (ChangesSlots) takes none, so taking a weapon off never drops what the off hand holds or shrinks a filled inventory.
        /// </summary>
        private void RejectBadRequirements(SkillDefinition definition)
        {
            bool hasUnknownBits = (definition.Weapons & ~ContentBlobBuilder.KnownWeaponTypes) != WeaponType.None || (definition.Armors & ~ContentBlobBuilder.KnownArmorTypes) != ArmorType.None;
            if (hasUnknownBits || (definition.Armors != ArmorType.None && !definition.IsPassive) || (IsBound(definition) && ChangesSlots(definition)))
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Skill '{definition.Key}' needs weapon types {definition.Weapons} and armor types {definition.Armors}; only known types, an armor type only on a passive skill, and none on a passive with PairedWeapons, ShieldBeside or an InventorySlotBonus.");
            }
        }

        /// <summary>Whether knowing the skill changes what the hands may hold (HandRights) or the bag's size.</summary>
        private bool ChangesSlots(SkillDefinition definition)
        {
            return definition.PairedWeapons != WeaponType.None || definition.ShieldBeside != WeaponType.None || definition.InventorySlotBonus != 0;
        }

        /// <summary>
        /// A pair has a weapon in each hand. A shield stands beside a one-handed weapon without any skill, and a bow needs the
        /// other hand to draw it.
        /// </summary>
        private void RejectBadHandTypes(SkillDefinition definition)
        {
            const WeaponType twoHandedMelee = WeaponType.TwoHandedSword | WeaponType.TwoHandedAxe | WeaponType.Spear | WeaponType.TwoHandedStaff;
            RejectTypesOutside(definition, nameof(definition.PairedWeapons), definition.PairedWeapons, EquipmentFit.OneHandedWeapons);
            RejectTypesOutside(definition, nameof(definition.ShieldBeside), definition.ShieldBeside, twoHandedMelee);
        }

        /// <summary>
        /// Only a passive needs a pair, and its weapons are then one-handed. A chance to parry needs the pair, a chance to strike back
        /// the chance to parry; both are permille, and a passive with them has one level.
        /// </summary>
        private void RejectBadParry(SkillDefinition definition)
        {
            if (definition.NeedsPair)
            {
                if (!definition.IsPassive || definition.Weapons == WeaponType.None)
                {
                    throw new ArgumentOutOfRangeException(nameof(definition), $"Skill '{definition.Key}' has NeedsPair; only a passive skill with one-handed Weapons may have it.");
                }

                RejectTypesOutside(definition, $"{nameof(definition.Weapons)} with {nameof(definition.NeedsPair)}", definition.Weapons, EquipmentFit.OneHandedWeapons);
            }

            int parry = definition.ParryChancePermille;
            if (parry < 0 || parry > Parry.MaxPermille || (parry > 0 && (!definition.NeedsPair || definition.Raises.Count > 0)))
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Skill '{definition.Key}' has ParryChancePermille {parry}; it must be 0…{Parry.MaxPermille}, and 0 on a skill without NeedsPair or with raises.");
            }

            int counter = definition.CounterChancePermille;
            if (counter < 0 || counter > Parry.MaxPermille || (counter > 0 && parry == 0))
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Skill '{definition.Key}' has CounterChancePermille {counter}; it must be 0…{Parry.MaxPermille}, and 0 on a skill without a ParryChancePermille.");
            }
        }

        private void RejectTypesOutside(SkillDefinition definition, string field, WeaponType types, WeaponType allowed)
        {
            if ((types & ~allowed) != WeaponType.None)
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Skill '{definition.Key}' has a {field} of {types}; only {allowed} may be in it.");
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
        /// exclusive group, so the effect ends only with its toggle, and without damage over time, which has no attack to count
        /// from. Its drain is ≥ 0 on every level. Any other skill has no toggle group and no drain, and any other effect ends by
        /// itself. Runs after the skills and effects are resolved, so every key is known.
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
            if (effect == null || effect.IsDebuff || effect.DurationTicks != 0 || effect.HasHits || !string.IsNullOrEmpty(effect.ExclusiveGroup))
            {
                throw new ArgumentOutOfRangeException(nameof(definitions), $"Skill '{toggle.Key}' is a toggle, so it needs an effect that is a buff, lasts 0 ticks (endless) and has no damage over time and no exclusive group; it has '{toggle.Effect}'.");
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
        /// (M7): a basic attack is a blow, and an enemy has no group. Only an enemy's skill may be a charge: a basic attack is
        /// struck from where its user stands, and a consumable's use is instant. An unknown key is left to the reference checks.
        /// What only an enemy decides to use (RejectEnemySkill) is no class's and no item's.
        /// </summary>
        public void RejectBadFixedSkills(ContentDefinitions definitions)
        {
            foreach (var characterClass in definitions.Classes)
            {
                RejectBadFixedSkill(definitions.Skills, characterClass.BasicAttackSkill, $"the basic attack of class '{characterClass.Key}'");
                characterClass.Skills.ForEach(skillKey => RejectEnemySkill(definitions.Skills, skillKey, $"a skill of class '{characterClass.Key}'"));
                characterClass.Learnable.ForEach(learnable => RejectEnemySkill(definitions.Skills, learnable.Skill, $"a skill of class '{characterClass.Key}'"));
            }

            foreach (var item in definitions.Items)
            {
                RejectBadFixedSkill(definitions.Skills, item.UseSkill, $"the use skill of item '{item.Key}'", canRevive: true);
                RejectEnemySkill(definitions.Skills, item.UseSkill, $"the use skill of item '{item.Key}'");
                RejectBadFixedSkill(definitions.Skills, item.BasicAttackSkill, $"the basic attack of item '{item.Key}'");
            }

            foreach (var enemy in definitions.Enemies)
            {
                RejectBadFixedSkill(definitions.Skills, enemy.BasicAttackSkill, $"the basic attack of enemy '{enemy.Key}'");
                foreach (var skillKey in enemy.Skills)
                {
                    RejectBadFixedSkill(definitions.Skills, skillKey, $"a skill of enemy '{enemy.Key}'", canCharge: true);
                }
            }
        }

        /// <summary>Only EnemyDecisionSystem picks the farthest and answers a health trigger, so in anybody else's hands neither would do anything.</summary>
        private void RejectEnemySkill(List<SkillDefinition> skills, string? skillKey, string use)
        {
            var skill = string.IsNullOrEmpty(skillKey) ? null : skills.Find(definition => definition.Key == skillKey);
            if (skill != null && (skill.PicksFarthest || skill.SummonCount > 0))
            {
                throw new ArgumentOutOfRangeException(nameof(skills), $"Skill '{skill.Key}' is {use}, so it can't pick the farthest (PicksFarthest) or call enemies (Summon): only an enemy's skill does.");
            }
        }

        /// <summary>
        /// An upgrade (Plan 06 M6) is a passive of one level that names the skill it upgrades and gives it at least one of extra
        /// hits, extra area, never less than nothing, and an extra effect (EffectContentBuilder.RejectBadExtraEffects); any other
        /// skill gives none. Runs after the skills are resolved, so every key is known.
        /// </summary>
        public void RejectBadUpgrades(ContentDefinitions definitions, KnownIds ids)
        {
            foreach (var skill in definitions.Skills)
            {
                bool givesAnything = skill.ExtraHits != 0 || skill.ExtraAreaRadius != 0f || !string.IsNullOrEmpty(skill.ExtraEffect);
                if (string.IsNullOrEmpty(skill.UpgradedSkill))
                {
                    if (givesAnything)
                    {
                        throw new ArgumentOutOfRangeException(nameof(definitions), $"Skill '{skill.Key}' upgrades no skill, so it has no ExtraHits, no ExtraAreaRadius and no ExtraEffect.");
                    }

                    continue;
                }

                bool badHits = skill.ExtraHits < 0 || skill.ExtraHits > ContentBlobBuilder.MaxHitCount;
                bool badArea = !float.IsFinite(skill.ExtraAreaRadius) || skill.ExtraAreaRadius < 0f;
                if (!skill.IsPassive || skill.Raises.Count > 0 || !givesAnything || badHits || badArea)
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Skill '{skill.Key}' upgrades '{skill.UpgradedSkill}' with ExtraHits {skill.ExtraHits} and ExtraAreaRadius {skill.ExtraAreaRadius.ToString(CultureInfo.InvariantCulture)}; an upgrade is a passive without raises, its hits are 0…{ContentBlobBuilder.MaxHitCount}, its area is finite and ≥ 0, and one of them is above 0 or it has an ExtraEffect.");
                }

                RejectBadUpgradedSkill(skill, definitions.Skills.Find(definition => definition.Key == skill.UpgradedSkill), definitions.Skills, ids);
            }
        }

        /// <summary>
        /// Only an active skill used on enemies that is no toggle and nobody's basic attack is upgraded: with extra hits only one
        /// that has a time between them, and with every upgrade it has it lands at most MaxHitCount; with extra area only one
        /// used on one enemy, since the size of an area from the user is the skill's Range; with an extra effect only one that no
        /// other upgrade gives one, since a use carries one (Swing.EffectUpgradeId). A charge ends in one blow at one enemy,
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

            var other = string.IsNullOrEmpty(upgrade.ExtraEffect) ? null : skills.Find(skill => skill != upgrade && skill.UpgradedSkill == upgraded.Key && !string.IsNullOrEmpty(skill.ExtraEffect));
            if (other != null)
            {
                throw new ArgumentOutOfRangeException(nameof(upgrade), $"Skills '{upgrade.Key}' and '{other.Key}' both give '{upgraded.Key}' an ExtraEffect; only one upgrade of a skill has one.");
            }

            long hits = upgraded.HitCount;
            foreach (var skill in skills)
            {
                hits += skill.UpgradedSkill == upgraded.Key ? skill.ExtraHits : 0;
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

        private void RejectBadFixedSkill(List<SkillDefinition> skills, string? skillKey, string use, bool canRevive = false, bool canCharge = false)
        {
            var skill = string.IsNullOrEmpty(skillKey) ? null : skills.Find(definition => definition.Key == skillKey);
            if (skill != null && skill.IsToggle)
            {
                throw new ArgumentOutOfRangeException(nameof(skills), $"Skill '{skill.Key}' is {use}, so it can't be a toggle.");
            }

            if (skill != null && skill.ChargeSpeed > 0f && !canCharge)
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
        /// No enemy's basic attack or enemy-targeted skill may reach beyond <see cref="DecisionRules.MinSearchRadius"/>, so
        /// nothing hits a character from outside its search distance, but for a charge that picks the farthest: its user lands beside
        /// whom it hits, so that one reaches as far as a character searches by default (Yura). It reads a skill's Range and AreaRadius alone, which
        /// holds because no enemy gets a ShotRange (UnitContentChecks.RejectModifierOnlyStats,
        /// <see cref="EffectContentBuilder.RejectRaisedEnemyShotRange"/>). Skipped without a search range (the default rules).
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
                RejectLongReach(enemy.Key, enemy.BasicAttackSkill, definitions.Skills, decisions);
                foreach (var skillKey in enemy.Skills)
                {
                    RejectLongReach(enemy.Key, skillKey, definitions.Skills, decisions);
                }
            }
        }

        private void RejectLongReach(string enemyKey, string skillKey, List<SkillDefinition> skills, in DecisionRules decisions)
        {
            var skill = skills.Find(definition => definition.Key == skillKey);
            bool landsBeside = skill.PicksFarthest && skill.ChargeSpeed > 0f;
            float limit = landsBeside ? decisions.DefaultSearchRadius : decisions.MinSearchRadius;
            // Range ends at the target's edge and the area starts at its center, so the target's body lies between the two. An
            // area from the user, a cone too, hits nobody whose edge is beyond its Range of the user's.
            float reach = skill.AreaRadius > 0f ? skill.Range + ContentBlobBuilder.MaxNarrowBodyRadius + skill.AreaRadius : skill.Range;
            if (skill.IsUsedOnEnemies && reach > limit)
            {
                string limitName = landsBeside ? nameof(DecisionRules.DefaultSearchRadius) : nameof(DecisionRules.MinSearchRadius);
                throw new ArgumentOutOfRangeException(nameof(skills), $"Enemy '{enemyKey}' uses '{skillKey}' with Range {skill.Range.ToString(CultureInfo.InvariantCulture)} and AreaRadius {skill.AreaRadius.ToString(CultureInfo.InvariantCulture)}, a reach of {reach.ToString(CultureInfo.InvariantCulture)}, beyond {limitName} {limit.ToString(CultureInfo.InvariantCulture)}: it would hit characters from outside their search distance.");
            }
        }
    }
}
