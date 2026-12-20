using Pit.Sim.Content;
using Pit.Sim.Units;
using Unity.Entities;

namespace Pit.Sim.AI
{
    /// <summary>
    /// The looped skill-bar slots of a character on autobattle: the first one worth using now, in slot order, and the target
    /// its skill is used on.
    /// </summary>
    internal struct LoopedSkills
    {
        /// <summary>
        /// The first looped skill-bar slot that is worth using now: a ready skill (a Self buff the character lacks, a Self
        /// heal when the character is below its heal threshold, a Group buff or heal when any living member of the group
        /// lacks the effect or is below its threshold, an Ally effect for a group member in range that lacks it, or an
        /// Enemy skill on the target in range) or a consumable whose trigger holds (see TryUseConsumable).
        /// </summary>
        public bool TryUseLoopedSkill(Entity character, Entity target, ref DecisionContext context)
        {
            var bar = context.SkillBars[character];
            var cooldowns = new SkillCooldownEditor(context.Cooldowns[character]);
            for (int slot = 0; slot < bar.Length; slot++)
            {
                if (!bar[slot].IsLooped)
                {
                    continue;
                }

                if (!bar[slot].ItemId.IsNone)
                {
                    if (TryUseConsumable(character, bar[slot].ItemId, cooldowns, ref context))
                    {
                        return true;
                    }

                    continue;
                }

                var skillId = bar[slot].SkillId;
                if (skillId.IsNone || !cooldowns.IsReady(skillId, context.Tick))
                {
                    continue;
                }

                int skillIndex = context.Content.Value.FindSkill(skillId);
                if (skillIndex < 0)
                {
                    continue;
                }

                ref var skill = ref context.Content.Value.Skills[skillIndex];
                if (TryChooseSkillTarget(character, target, ref skill, ref context, out var skillTarget))
                {
                    context.Act(character, skillId, skillTarget);
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Uses a consumable the inventory holds when its use skill is ready and its trigger holds: a buff whose effect is
        /// not active on the character, or a heal while health is below the character's HealThreshold. With none left the
        /// slot is skipped, and used again as soon as the item is back.
        /// </summary>
        private bool TryUseConsumable(Entity character, ContentId itemId, SkillCooldownEditor cooldowns, ref DecisionContext context)
        {
            int skillIndex = context.Content.Value.FindSkill(context.Content.Value.UsedSkill(default, itemId));
            if (skillIndex < 0)
            {
                return false;
            }

            ref var skill = ref context.Content.Value.Skills[skillIndex];
            if (!cooldowns.IsReady(skill.Id, context.Tick) || !context.HasItem(character, itemId))
            {
                return false;
            }

            bool isWanted = context.Content.Value.Items[context.Content.Value.FindItem(itemId)].UseTrigger == ConsumableTrigger.LowHealth
                ? context.IsBelowHealThreshold(character)
                : !context.HasEffect(character, skill.EffectId);
            if (!isWanted)
            {
                return false;
            }

            context.Act(character, skill.Id, character, itemId);
            return true;
        }

        private bool TryChooseSkillTarget(Entity character, Entity target, ref SkillBlob skill, ref DecisionContext context, out Entity skillTarget)
        {
            skillTarget = Entity.Null;
            switch (skill.Target)
            {
                case SkillTarget.Self:
                    skillTarget = character;
                    return IsWanted(character, ref skill, ref context);

                case SkillTarget.Group:
                    skillTarget = character;
                    return IsWantedByGroup(character, ref skill, ref context);

                case SkillTarget.Ally:
                    return TryFindAllyInNeed(character, ref skill, ref context, out skillTarget);

                case SkillTarget.Enemy:
                    skillTarget = target;
                    return target != Entity.Null && context.Body(character).EdgeDistanceTo(context.Body(target)) <= skill.Range;

                default:
                    return false;
            }
        }

        /// <summary>
        /// Worth using on this unit: its effect is missing, or it heals and the unit is below its heal threshold. A skill
        /// with neither an effect nor a heal is always worth using.
        /// </summary>
        private bool IsWanted(Entity unit, ref SkillBlob skill, ref DecisionContext context)
        {
            bool hasEffect = !skill.EffectId.IsNone;
            bool heals = skill.Heals;
            return (!hasEffect && !heals)
                || (hasEffect && !context.HasEffect(unit, skill.EffectId))
                || (heals && context.IsBelowHealThreshold(unit));
        }

        /// <summary>
        /// A Group skill is worth using when it is worth using on the character itself or on any other member of its group
        /// that it would reach (GroupReach, as SkillHits collects them): one lacks the effect, or it heals and one is below
        /// its heal threshold.
        /// </summary>
        private bool IsWantedByGroup(Entity character, ref SkillBlob skill, ref DecisionContext context)
        {
            if (IsWanted(character, ref skill, ref context))
            {
                return true;
            }

            var group = context.GroupMembers[character].Group;
            if (!context.GroupEntries.HasBuffer(group))
            {
                return false;
            }

            var reach = context.Reach;
            var body = context.Body(character);
            var members = context.GroupEntries[group];
            for (int i = 0; i < members.Length; i++)
            {
                var member = members[i].Character;
                if (member != character && reach.Reaches(body, context.LocationIndex, member, skill.Range) && IsWanted(member, ref skill, ref context))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// The first member of the character's group (itself included) in range and alive here (GroupReach) that the skill
        /// is worth using on: its effect is missing, or it heals and the member is below its heal threshold.
        /// </summary>
        private bool TryFindAllyInNeed(Entity character, ref SkillBlob skill, ref DecisionContext context, out Entity ally)
        {
            ally = Entity.Null;
            var group = context.GroupMembers[character].Group;
            if (!context.GroupEntries.HasBuffer(group))
            {
                return false;
            }

            var reach = context.Reach;
            var body = context.Body(character);
            var members = context.GroupEntries[group];
            for (int i = 0; i < members.Length; i++)
            {
                var member = members[i].Character;
                if (reach.Reaches(body, context.LocationIndex, member, skill.Range) && IsWanted(member, ref skill, ref context))
                {
                    ally = member;
                    return true;
                }
            }

            return false;
        }
    }
}
