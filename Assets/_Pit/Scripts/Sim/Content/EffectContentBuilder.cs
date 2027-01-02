#nullable enable
using System;
using System.Collections.Generic;
using Pit.Sim.Stats;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Content
{
    /// <summary>
    /// Bakes the effects and checks the skills that apply them: the effect's chance, a debuff's and a taunt's target, who
    /// taunts, a raised shot range, the effect an upgrade adds and the shots an effect launches.
    /// </summary>
    internal sealed class EffectContentBuilder
    {
        private readonly ContentKeys _keys;
        private readonly BlockContentChecks _blocks;

        public EffectContentBuilder(ContentKeys keys, BlockContentChecks blocks)
        {
            _keys = keys;
            _blocks = blocks;
        }

        /// <summary>
        /// Effects with their exclusive group baked as the id of its name (none for an empty one); only a buff may have a
        /// group (Yura, 2026-12-21, Plan 06 M3) and only a debuff may taunt or stun, never both: a stunned enemy attacks
        /// nobody. A duration of 0 is an endless effect, whose use <see cref="SkillContentBuilder.RejectBadToggles"/> checks.
        /// Damage over time has an interval of at least a tick and a duration that is a multiple of it: its hits come by the
        /// clock (EffectRules.IsHitTick), and only so does every application make the same number of them. Healing over time
        /// (EffectDefinition.HitsHeal) is a buff that does nothing else and has no group: which of two stays is asked by what a
        /// hit gives (ExclusiveEffects).
        /// </summary>
        public void BuildEffects(ref BlobBuilder builder, ref ContentBlob root, List<EffectDefinition> definitions, KnownIds ids)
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

                bool hasBadHits = definition.HasHits && (definition.HitIntervalTicks < 1 || definition.DurationTicks % definition.HitIntervalTicks != 0);
                if (definition.HitAttackPercent < 0 || definition.HitMagicAttackPercent < 0 || hasBadHits)
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Effect '{definition.Key}' takes {definition.HitAttackPercent}% of physical and {definition.HitMagicAttackPercent}% of magic attack every {definition.HitIntervalTicks} ticks for {definition.DurationTicks}; the percents must be ≥ 0, and with one above 0 the interval at least 1 and the duration a multiple of it.");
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

                if (definition.HitsHeal && (!definition.HasHits || definition.IsDebuff || definition.Modifiers.Count > 0 || hasGroup || !string.IsNullOrEmpty(definition.LaunchedSkill)))
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Effect '{definition.Key}' heals by its hits, so it must have a percent above 0 and be a buff without modifiers, an exclusive group and a LaunchedSkill.");
                }

                ref var entry = ref array[i];
                entry.Id = new ContentId(definition.Key);
                entry.IsDebuff = definition.IsDebuff;
                entry.DurationTicks = definition.DurationTicks;
                entry.HitAttackPercent = definition.HitAttackPercent;
                entry.HitMagicAttackPercent = definition.HitMagicAttackPercent;
                entry.HitIntervalTicks = definition.HitIntervalTicks;
                entry.HitsHeal = definition.HitsHeal;
                entry.IsTaunt = definition.IsTaunt;
                entry.IsStun = definition.IsStun;
                entry.LaunchedSkillId = _keys.ResolveOptional(definition.LaunchedSkill, ids.Skills, "skill", definition.Key);
                entry.GroupId = hasGroup ? new ContentId(definition.ExclusiveGroup) : default;
                _blocks.RejectBadModifiers(definition.Modifiers, $"Effect '{definition.Key}'");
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

        /// <summary>A chance is a permille, 0…1000, on every skill, one without an effect too.</summary>
        public void RejectBadChances(ContentDefinitions definitions)
        {
            foreach (var skill in definitions.Skills)
            {
                if (skill.EffectChancePermille < 0 || skill.EffectChancePermille > 1000)
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Skill '{skill.Key}' has EffectChancePermille {skill.EffectChancePermille}; it must be 0…1000.");
                }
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
        /// farther than <see cref="SkillContentBuilder.RejectLongEnemyReach"/> checked. Runs after the effects are resolved, so
        /// every effect key is known.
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
                if (RaisesShotRange(effect))
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Skill '{skill.Key}' is used on enemies and its effect '{effect.Key}' raises ShotRange: the enemy would shoot from beyond the reach the bake checks.");
                }
            }
        }

        /// <summary>
        /// No effect that can land on an enemy changes a base stat, which enemies don't have: neither a skill used on enemies,
        /// unless only enemies have it (theirs lands on characters), nor an enemy's skill used on its own side. Runs after the
        /// effects are resolved, so every effect key is known.
        /// </summary>
        public void RejectBaseStatsOnEnemies(ContentDefinitions definitions)
        {
            foreach (var skill in definitions.Skills)
            {
                var effect = definitions.Effects.Find(definition => definition.Key == skill.Effect);
                int changed = effect == null ? -1 : effect.Modifiers.FindIndex(modifier => default(BaseStatBlock).Holds(modifier.Stat));
                if (changed < 0)
                {
                    continue;
                }

                bool isEnemys = IsEnemys(skill.Key, definitions);
                bool landsOnEnemies = skill.IsUsedOnEnemies ? !isEnemys || IsCharacters(skill.Key, definitions) : isEnemys;
                if (landsOnEnemies)
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Skill '{skill.Key}' puts its effect '{effect!.Key}' on enemies, and it changes {effect.Modifiers[changed].Stat}: an enemy has no base stats.");
                }
            }
        }

        /// <summary>Whether a class or an item gives the skill to a character.</summary>
        private bool IsCharacters(string skillKey, ContentDefinitions definitions)
        {
            return definitions.Classes.Exists(characterClass => characterClass.BasicAttackSkill == skillKey || characterClass.Skills.Contains(skillKey) || characterClass.Learnable.Exists(learnable => learnable.Skill == skillKey))
                || definitions.Items.Exists(item => item.BasicAttackSkill == skillKey || item.UseSkill == skillKey);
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

        /// <summary>
        /// Only a skill used on enemies has a debuff: any other lands on its user's own side, a consumable's use skill too. Runs
        /// after <see cref="RejectBadTaunts"/> and <see cref="SkillContentBuilder.RejectBadToggles"/>, which say more about a
        /// taunt and a toggle.
        /// </summary>
        public void RejectDebuffsOnFriends(ContentDefinitions definitions)
        {
            foreach (var skill in definitions.Skills)
            {
                if (!skill.IsUsedOnEnemies && definitions.Effects.Exists(effect => effect.IsDebuff && effect.Key == skill.Effect))
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Skill '{skill.Key}' has target {skill.Target}, but its effect '{skill.Effect}' is a debuff; only a skill used on enemies has one.");
                }
            }
        }

        /// <summary>
        /// Only a debuff deals damage over time; the hits of a buff heal. Runs after
        /// <see cref="SkillContentBuilder.RejectBadToggles"/>, which says more about a toggle.
        /// </summary>
        public void RejectBuffsWithHits(ContentDefinitions definitions)
        {
            var hitting = definitions.Effects.Find(effect => effect.HasHits && !effect.HitsHeal && !effect.IsDebuff);
            if (hitting != null)
            {
                throw new ArgumentOutOfRangeException(nameof(definitions), $"Effect '{hitting.Key}' deals damage over time, so it must be a debuff.");
            }
        }

        /// <summary>
        /// An effect that launches shots (EffectDefinition.LaunchedSkill) is a buff that no enemy gets: EffectLaunchSystem asks
        /// characters alone. What it launches is a plain shot that nobody uses by itself, with nothing that only a use of a skill
        /// asks for (a cast, an upgrade) or that several levels would hold, and a shot is away for at least the time between two
        /// launches, by which the system knows the last one. One effect launches it, so that a shot tells whose it is. Runs after the
        /// effects are resolved, so every key is known.
        /// </summary>
        public void RejectBadLaunches(ContentDefinitions definitions)
        {
            foreach (var effect in definitions.Effects)
            {
                if (string.IsNullOrEmpty(effect.LaunchedSkill))
                {
                    continue;
                }

                if (effect.IsDebuff)
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Effect '{effect.Key}' launches '{effect.LaunchedSkill}', so it must be a buff.");
                }

                var shot = definitions.Skills.Find(skill => skill.Key == effect.LaunchedSkill);
                bool isPlain = shot.ProjectileSpeed > 0f && shot.AreaRadius == 0f && shot.MinRange == 0f && !shot.PicksFarthest && shot.ImpactTicks == 0 && shot.ManaCost == 0 && shot.Weapons == WeaponType.None && shot.Raises.Count == 0;
                bool isUsed = IsCharacters(shot.Key, definitions) || IsEnemys(shot.Key, definitions);
                if (!isPlain || isUsed || shot.CooldownTicks < math.max(1, shot.HitIntervalTicks))
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Skill '{shot.Key}' is launched by the effect '{effect.Key}'; it must be a shot that nobody has, without AreaRadius, MinRange, PicksFarthest, ImpactTicks, mana, weapons or raises, and with CooldownTicks {shot.CooldownTicks} at least 1 and its HitIntervalTicks {shot.HitIntervalTicks}.");
                }

                var other = definitions.Effects.Find(candidate => candidate != effect && candidate.LaunchedSkill == shot.Key);
                if (other != null)
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Effects '{effect.Key}' and '{other.Key}' both launch '{shot.Key}'; a shot has one effect that launches it.");
                }

                var upgrade = definitions.Skills.Find(skill => skill.UpgradedSkill == shot.Key);
                if (upgrade != null)
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Skill '{upgrade.Key}' upgrades '{shot.Key}', which the effect '{effect.Key}' launches; nobody knows that skill, so it has no upgrade.");
                }

                var onEnemies = definitions.Skills.Find(skill => skill.Effect == effect.Key && (skill.IsUsedOnEnemies || IsEnemys(skill.Key, definitions)));
                if (onEnemies != null)
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Skill '{onEnemies.Key}' puts its effect '{effect.Key}' on enemies, and it launches '{shot.Key}': only a character's effect does.");
                }
            }
        }

        private bool IsEnemys(string skillKey, ContentDefinitions definitions)
        {
            return definitions.Enemies.Exists(enemy => enemy.BasicAttackSkill == skillKey || enemy.Skills.Contains(skillKey));
        }

        /// <summary>
        /// The effect an upgrade adds to its skill lands on enemies whatever the upgrade's own target, so it is held to what the
        /// effect of a skill used on enemies is: a debuff, for sure if it stuns, that raises no shot range and changes no base stat.
        /// Runs after <see cref="SkillContentBuilder.RejectBadUpgrades"/>, so only an upgrade has one.
        /// </summary>
        public void RejectBadExtraEffects(ContentDefinitions definitions)
        {
            foreach (var skill in definitions.Skills)
            {
                if (string.IsNullOrEmpty(skill.ExtraEffect))
                {
                    continue;
                }

                var effect = definitions.Effects.Find(definition => definition.Key == skill.ExtraEffect);
                bool isChancyStun = effect.IsStun && skill.EffectChancePermille < 1000;
                if (!effect.IsDebuff || isChancyStun || RaisesShotRange(effect) || effect.Modifiers.Exists(modifier => default(BaseStatBlock).Holds(modifier.Stat)))
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Skill '{skill.Key}' adds the effect '{effect.Key}' with EffectChancePermille {skill.EffectChancePermille} to '{skill.UpgradedSkill}'; it lands on enemies, so it must be a debuff that raises no ShotRange and changes no base stat, and a stun's chance must be 1000.");
                }
            }
        }

        private bool RaisesShotRange(EffectDefinition effect)
        {
            return effect.Modifiers.Exists(modifier => modifier.Stat == StatType.ShotRange && (modifier.Flat > 0 || modifier.Percent > 0));
        }

        private bool IsTaunting(SkillDefinition skill, List<EffectDefinition> effects)
        {
            return !string.IsNullOrEmpty(skill.Effect) && effects.Exists(effect => effect.Key == skill.Effect && effect.IsTaunt);
        }
    }
}
