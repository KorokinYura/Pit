using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Effects;
using Pit.Sim.Navigation;
using Pit.Sim.Physics;
using Pit.Sim.Units;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.AI
{
    /// <summary>
    /// The looped skill-bar slots of a character on autobattle: the first one worth using now, in slot order after any needed
    /// consumable that restores health or mana, and the target its skill is used on; for one that raises the dead, the body
    /// to walk to; and, for a character whose auto-attack is off, the reach it waits for them at.
    /// </summary>
    internal struct LoopedSkills
    {
        /// <summary>
        /// Uses the looped skill-bar slot worth using now: a consumable that restores what the character is low on, whatever its
        /// slot (TryUseNeededRestorative), else the first in slot order that is a usable skill worth using or a consumable whose
        /// trigger holds (TryUseConsumable). A skill is worth using by whom it is for:
        /// Self: a buff the character lacks, a heal or mana restore when it is below its heal or mana threshold.
        /// Group: the same of the character or any living member in range; a heal may ask for several below their thresholds
        /// (SkillBlob.LeastInNeed).
        /// Ally: a member in range that needs it (TryFindAllyInNeed). FallenAlly: a dead member it can raise from here (RaiseTargets).
        /// Enemies: one that pushes around its user when it would hit anybody now, the target or not (TryFindAnyoneAround); one for
        /// whoever comes near when it would hit the target or an enemy that fights the group (TryFindFighterAround); any other when
        /// its reach covers the target, the line it may need included, so a single enemy is enough for one that hits every enemy
        /// around or in front.
        /// A unit "lacks" a buff when it holds neither the effect nor one of its exclusive group at the level the use counts at or
        /// higher (DecisionContext.WantsEffect), so a buff the swing start would refuse is skipped for the next slot. It lacks a
        /// healing over time when it is below its heal threshold and holds none of it. Skipped too are a buff that costs mana while
        /// there is nothing to fight, and a gift of mana from one short of it (IsWorthItsMana).
        /// </summary>
        public bool TryUseLoopedSkill(Entity character, Entity target, ref DecisionContext context)
        {
            if (TryUseNeededRestorative(character, ref context))
            {
                return true;
            }

            var bar = context.SkillBars[character];
            for (int slot = 0; slot < bar.Length; slot++)
            {
                if (!bar[slot].IsLooped)
                {
                    continue;
                }

                if (!bar[slot].ItemId.IsNone)
                {
                    if (TryUseConsumable(character, bar[slot].ItemId, ref context))
                    {
                        return true;
                    }

                    continue;
                }

                var skillId = bar[slot].SkillId;
                if (skillId.IsNone)
                {
                    continue;
                }

                int skillIndex = context.Content.Value.FindSkill(skillId);
                if (skillIndex < 0)
                {
                    continue;
                }

                ref var skill = ref context.Content.Value.Skills[skillIndex];
                if (context.CanUse(character, ref skill, default)
                    && IsWorthItsMana(character, target, ref skill, ref context)
                    && TryChooseSkillTarget(character, target, ref skill, ref context, out var skillTarget))
                {
                    context.Act(character, skillId, skillTarget);
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// The dead member the character walks to so as to raise it (RaiseTargets.TryFindToWalkTo), the place its body lies at, and the
        /// reach it is raised from: that of the first looped skill or consumable that raises the dead and can be used now
        /// (SkillUsability), so nobody walks to a body it could then do nothing with. False without such a slot or body. The body may
        /// lie in range already: TryUseLoopedSkill then uses the slot.
        /// </summary>
        /// <param name="canAttack">The character has an attack and somebody to use it on, so it drops a body its walk is held up at.</param>
        public bool TryFindBodyToWalkTo(Entity character, in NavGridView map, bool canAttack, ref DecisionContext context, out Entity member, out UnitBody body, out SkillReach reach)
        {
            member = Entity.Null;
            body = default;
            reach = default;
            var bar = context.SkillBars[character];
            for (int slot = 0; slot < bar.Length; slot++)
            {
                if (!bar[slot].IsLooped)
                {
                    continue;
                }

                int skillIndex = context.Content.Value.FindSkill(context.Content.Value.UsedSkill(bar[slot].SkillId, bar[slot].ItemId));
                if (skillIndex < 0)
                {
                    continue;
                }

                ref var skill = ref context.Content.Value.Skills[skillIndex];
                if (skill.Target == SkillTarget.FallenAlly && context.CanUse(character, ref skill, bar[slot].ItemId))
                {
                    // The bodies to walk to are the same for every such slot, so the first one decides.
                    int level = context.Levels.LevelOfUse(character, ref skill, bar[slot].ItemId, ref context.Content.Value);
                    reach = context.ReachOf(character, ref skill, level);
                    bool isFound = default(RaiseTargets).TryFindToWalkTo(character, map, canAttack, ref context, out member, out var place);
                    body = new UnitBody(place, 0f);
                    return isFound;
                }
            }

            return false;
        }

        /// <summary>
        /// The reach all looped skills that deal damage (a taunt is no attack to wait for) and that nothing refuses but their mana,
        /// their cooldown or a stun, which waiting cures (SkillUsability.CheckLasting), can strike from: the shortest of their
        /// ranges, with a clear line when any of them needs one (SkillReach.With). A stunned character so keeps the reach it picks
        /// its target at. A skill with a MinRange is left out: beside its target it would never strike. So is one for whoever
        /// comes near (SkillBlob.StrikesWhoComesNear), which is no reason to come near anybody. False when there is none, so
        /// waiting would bring no strike.
        /// </summary>
        public bool TryFindAttackReach(Entity character, ref DecisionContext context, out SkillReach reach)
        {
            reach = default;
            bool isFound = false;
            var bar = context.SkillBars[character];
            for (int slot = 0; slot < bar.Length; slot++)
            {
                if (!bar[slot].IsLooped || bar[slot].SkillId.IsNone)
                {
                    continue;
                }

                int skillIndex = context.Content.Value.FindSkill(bar[slot].SkillId);
                if (skillIndex < 0)
                {
                    continue;
                }

                ref var skill = ref context.Content.Value.Skills[skillIndex];
                int level = context.Levels.LevelOf(character, ref skill);
                bool isAttack = skill.IsUsedOnEnemies && !skill.StrikesWhoComesNear && skill.AtLevel(level).Damages;
                if (!isAttack || skill.MinRange > 0f || context.Usability.CheckLasting(character, ref skill, context.Content) != SkillUseResult.None)
                {
                    continue;
                }

                var skillReach = context.ReachOf(character, ref skill, level);
                reach = isFound ? reach.With(skillReach) : skillReach;
                isFound = true;
            }

            return isFound;
        }

        /// <summary>
        /// Mana is scarce, so a skill that costs some at its known level and is a buff and nothing more
        /// (ExclusiveEffects.IsBuffOnly) waits until the character has a target to attack or a living enemy is near
        /// (DecisionContext.IsEnemyNear) that it doesn't spare: while DecisionContext.SparesCalm nobody but calm ones is near.
        /// One that costs mana and restores it to an ally waits while the character is below its own mana threshold. Every other skill is
        /// worth its mana, a healing over time too: it is wanted only by the wounded (DecisionContext.WantsEffect).
        /// </summary>
        private bool IsWorthItsMana(Entity character, Entity target, ref SkillBlob skill, ref DecisionContext context)
        {
            bool givesMana = skill.Target == SkillTarget.Ally && skill.RestoresMana;
            if (!givesMana && (target != Entity.Null || (context.IsEnemyNear && !context.SparesCalm)))
            {
                return true;
            }

            ref var level = ref skill.AtLevel(context.Levels.LevelOf(character, ref skill));
            if (givesMana)
            {
                return level.ManaCost == 0 || !context.IsBelowManaThreshold(character);
            }

            return level.ManaCost == 0 || context.HealsOverTime(skill.EffectId) || !default(ExclusiveEffects).IsBuffOnly(ref skill, ref level, ref context.Content.Value);
        }

        /// <summary>
        /// Uses the first looped consumable, in slot order, that restores what the character is low on. A character at or above
        /// both its thresholds pays only for asking them here.
        /// </summary>
        private bool TryUseNeededRestorative(Entity character, ref DecisionContext context)
        {
            bool isHealthLow = context.IsBelowHealThreshold(character);
            bool isManaLow = context.IsBelowManaThreshold(character);
            if (!isHealthLow && !isManaLow)
            {
                return false;
            }

            var bar = context.SkillBars[character];
            for (int slot = 0; slot < bar.Length; slot++)
            {
                if (bar[slot].IsLooped && Restores(bar[slot].ItemId, isHealthLow, isManaLow, ref context) && TryUseConsumable(character, bar[slot].ItemId, ref context))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Whether the item is a consumable that autobattle uses for what is low; false for none and for one not in the content.
        /// Asked before TryUseConsumable, which looks through the inventory.
        /// </summary>
        private bool Restores(ContentId itemId, bool isHealthLow, bool isManaLow, ref DecisionContext context)
        {
            int item = itemId.IsNone ? -1 : context.Content.Value.FindItem(itemId);
            if (item < 0)
            {
                return false;
            }

            var trigger = context.Content.Value.Items[item].UseTrigger;
            return (isHealthLow && trigger == ConsumableTrigger.LowHealth) || (isManaLow && trigger == ConsumableTrigger.LowMana);
        }

        /// <summary>
        /// Uses a consumable when its use skill can be used with it now (SkillUsability: ready, and the inventory holds one)
        /// and its trigger holds (TryChooseItemTarget). With none left the slot is skipped, and used again as soon as the item is back.
        /// </summary>
        private bool TryUseConsumable(Entity character, ContentId itemId, ref DecisionContext context)
        {
            int skillIndex = context.Content.Value.FindSkill(context.Content.Value.UsedSkill(default, itemId));
            if (skillIndex < 0)
            {
                return false;
            }

            ref var skill = ref context.Content.Value.Skills[skillIndex];
            if (!context.CanUse(character, ref skill, itemId) || !TryChooseItemTarget(character, itemId, ref skill, ref context, out var itemTarget))
            {
                return false;
            }

            context.Act(character, skill.Id, itemTarget, itemId);
            return true;
        }

        /// <summary>
        /// Whether the consumable's trigger holds: health below the character's HealThreshold, mana below its ManaThreshold, a dead
        /// member it can raise from here (RaiseTargets), or a buff the character lacks at the item's EffectPriority
        /// (DecisionContext.WantsEffect); and whom it is used on, that member or the character itself.
        /// </summary>
        private bool TryChooseItemTarget(Entity character, ContentId itemId, ref SkillBlob skill, ref DecisionContext context, out Entity itemTarget)
        {
            itemTarget = character;
            switch (context.Content.Value.Items[context.Content.Value.FindItem(itemId)].UseTrigger)
            {
                case ConsumableTrigger.LowHealth:
                    return context.IsBelowHealThreshold(character);

                case ConsumableTrigger.LowMana:
                    return context.IsBelowManaThreshold(character);

                case ConsumableTrigger.FallenMember:
                    return default(RaiseTargets).TryFindInRange(character, ref skill, context.Levels.LevelOfUse(character, ref skill, itemId, ref context.Content.Value), ref context, out itemTarget);

                default:
                    return context.WantsEffect(character, skill.EffectId, context.Levels.LevelOfUse(character, ref skill, itemId, ref context.Content.Value));
            }
        }

        /// <summary>
        /// Every skill but a Self one reaches as far as at the level the use counts at; a Self, Group or Ally skill's buff would
        /// land at that level too.
        /// </summary>
        private bool TryChooseSkillTarget(Entity character, Entity target, ref SkillBlob skill, ref DecisionContext context, out Entity skillTarget)
        {
            skillTarget = Entity.Null;
            switch (skill.Target)
            {
                case SkillTarget.Self:
                    skillTarget = character;
                    return IsWanted(character, ref skill, context.Levels.LevelOf(character, ref skill), ref context);

                case SkillTarget.Group:
                    skillTarget = character;
                    return IsWantedByGroup(character, ref skill, context.Levels.LevelOf(character, ref skill), ref context);

                case SkillTarget.Ally:
                    return TryFindAllyInNeed(character, ref skill, context.Levels.LevelOf(character, ref skill), ref context, out skillTarget);

                case SkillTarget.EnemiesAround when skill.StrikesWhoComesNear:
                    return TryFindFighterAround(character, target, ref skill, ref context, out skillTarget);

                case SkillTarget.EnemiesAround when skill.PushesAround:
                    return TryFindAnyoneAround(character, target, ref skill, ref context, out skillTarget);

                case SkillTarget.Enemy:
                case SkillTarget.EnemiesAround:
                case SkillTarget.EnemiesInCone:
                    skillTarget = target;
                    return target != Entity.Null && context.ReachOf(character, ref skill, context.Levels.LevelOf(character, ref skill)).Covers(context.Body(character), context.Body(target), context.Line);

                case SkillTarget.FallenAlly:
                    return default(RaiseTargets).TryFindInRange(character, ref skill, context.Levels.LevelOf(character, ref skill), ref context, out skillTarget);

                default:
                    return false;
            }
        }

        /// <summary>
        /// Whether the skill, which strikes all around its user, would hit anybody. It is used on the character's target when that
        /// is among them, else on the nearest one: the character only turns to it. Those it spares (DecisionContext.SparesCalm) are
        /// no reason to use it.
        /// </summary>
        private bool TryFindAnyoneAround(Entity character, Entity target, ref SkillBlob skill, ref DecisionContext context, out Entity skillTarget)
        {
            skillTarget = Entity.Null;
            if (!TryCollectAround(character, target, ref skill, ref context))
            {
                return false;
            }

            if (context.HitTargets.Contains(target))
            {
                skillTarget = target;
                return true;
            }

            foreach (var enemy in context.HitTargets)
            {
                if (!context.SparesCalm || !context.Temper.IsCalmPassive(enemy))
                {
                    skillTarget = enemy;
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Whether the skill would hit the character's target or, else, an enemy whose own target is a member of its group, and
        /// which: those who are there for the group, so the skill alone never wakes a calm pack the character walks past.
        /// </summary>
        private bool TryFindFighterAround(Entity character, Entity target, ref SkillBlob skill, ref DecisionContext context, out Entity skillTarget)
        {
            skillTarget = Entity.Null;
            if (!TryCollectAround(character, target, ref skill, ref context))
            {
                return false;
            }

            if (context.HitTargets.Contains(target))
            {
                skillTarget = target;
                return true;
            }

            var group = context.GroupMembers[character].Group;
            foreach (var enemy in context.HitTargets)
            {
                if (context.Picks.IsAttackingGroup(enemy, group))
                {
                    skillTarget = enemy;
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Fills HitTargets with whom a skill that strikes all around its user would hit if it started now, as the swing start
        /// asks it later in the tick (SkillHits.CollectStartTargets), but for those its own shots are sure to kill (SureKills) and
        /// a Dummy; false for nobody, and for a skill that reaches only calm ones the character spares (DecisionContext.SparesCalm).
        /// </summary>
        private bool TryCollectAround(Entity character, Entity target, ref SkillBlob skill, ref DecisionContext context)
        {
            int level = context.Levels.LevelOf(character, ref skill);
            float range = context.ReachOf(character, ref skill, level).Range;
            // Just measured over every living enemy here (AutobattleTargets): with nobody that near the query would find nobody.
            if (context.NearestEnemyDistance > range
                || (context.SparesCalm && range <= context.LootSafeRadius)
                || context.Hits.CollectStartTargets(character, target, default, ref skill, level, context.Content, context.Combat, context.EffectRules, context.Line, context.Sensor, ref context.HitTargets) != SkillUseResult.Used)
            {
                return false;
            }

            var sureKills = context.SureKills.Of(character);
            for (int i = context.HitTargets.Length - 1; i >= 0; i--)
            {
                if (sureKills.Contains(context.HitTargets[i]) || context.Dummies.HasComponent(context.HitTargets[i]))
                {
                    context.HitTargets.RemoveAt(i);
                }
            }

            return context.HitTargets.Length > 0;
        }

        /// <summary>
        /// Worth using on this unit: it lacks the effect at <paramref name="level"/> (DecisionContext.WantsEffect), or the
        /// skill heals and the unit is below its heal threshold, or it restores mana and the unit is below its mana
        /// threshold. A skill with none of the three is always worth using.
        /// </summary>
        private bool IsWanted(Entity unit, ref SkillBlob skill, int level, ref DecisionContext context)
        {
            bool hasEffect = !skill.EffectId.IsNone;
            bool heals = skill.Heals;
            bool restoresMana = skill.RestoresMana;
            return (!hasEffect && !heals && !restoresMana)
                || (hasEffect && context.WantsEffect(unit, skill.EffectId, level))
                || (heals && context.IsBelowHealThreshold(unit))
                || (restoresMana && context.IsBelowManaThreshold(unit));
        }

        /// <summary>
        /// A Group skill is worth using when it is worth using on the character itself or on any other member of its group
        /// that it would reach (GroupReach, as SkillHits collects them); see IsWanted. One that asks for several in need
        /// (SkillBlob.LeastInNeed) is when so many of them are below their own heal thresholds.
        /// </summary>
        private bool IsWantedByGroup(Entity character, ref SkillBlob skill, int level, ref DecisionContext context)
        {
            int missing = skill.LeastInNeed - (IsInNeed(character, ref skill, level, ref context) ? 1 : 0);
            if (missing <= 0)
            {
                return true;
            }

            var group = context.GroupMembers[character].Group;
            if (!context.GroupEntries.HasBuffer(group))
            {
                return false;
            }

            var reach = context.Reach;
            float range = context.ReachOf(character, ref skill, level).Range;
            var body = context.Body(character);
            var members = context.GroupEntries[group];
            for (int i = 0; i < members.Length; i++)
            {
                var member = members[i].Character;
                if (member != character
                    && reach.Reaches(body, context.LocationIndex, member, range)
                    && IsInNeed(member, ref skill, level, ref context)
                    && --missing <= 0)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Whether the unit counts for a Group skill: below its heal threshold for one that asks for several, else IsWanted.</summary>
        private bool IsInNeed(Entity unit, ref SkillBlob skill, int level, ref DecisionContext context)
        {
            return skill.LeastInNeed > 1 ? context.IsBelowHealThreshold(unit) : IsWanted(unit, ref skill, level, ref context);
        }

        /// <summary>
        /// Of the members of the character's group (itself included) in range and alive here (GroupReach) that the skill is
        /// worth using on (IsWanted, so a heal or a gift of mana by each one's own threshold) and that may get it (not one who knows a
        /// skill with SkillBlob.SkipsItsKnowers): the one with the lowest health share (HealthShares) for a skill that heals, at once or
        /// over time, with the lowest mana share (ManaShares) for one that restores mana, the first in the group's order for any other.
        /// </summary>
        private bool TryFindAllyInNeed(Entity character, ref SkillBlob skill, int level, ref DecisionContext context, out Entity ally)
        {
            ally = Entity.Null;
            var group = context.GroupMembers[character].Group;
            if (!context.GroupEntries.HasBuffer(group))
            {
                return false;
            }

            var reach = context.Reach;
            var healthShares = context.HealthShares;
            var manaShares = context.ManaShares;
            float range = context.ReachOf(character, ref skill, level).Range;
            var body = context.Body(character);
            var members = context.GroupEntries[group];
            bool heals = skill.Heals || context.HealsOverTime(skill.EffectId);
            bool isSearching = true;
            for (int i = 0; i < members.Length && isSearching; i++)
            {
                var member = members[i].Character;
                if (reach.Reaches(body, context.LocationIndex, member, range)
                    && IsWanted(member, ref skill, level, ref context)
                    && !(skill.SkipsItsKnowers && context.Levels.Knows(member, skill.Id))
                    && (ally == Entity.Null || (heals ? healthShares.IsLower(member, ally) : manaShares.IsLower(member, ally))))
                {
                    ally = member;
                    isSearching = heals || skill.RestoresMana;
                }
            }

            return ally != Entity.Null;
        }
    }
}
