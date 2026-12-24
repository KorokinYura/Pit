using Pit.Presentation;
using Pit.Sim.Content;
using Pit.Sim.Effects;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Unity.Collections;
using Unity.Entities;

namespace Pit.UI.Common
{
    /// <summary>
    /// Whether a character can use a skill now, as the bottom bar and the skills window show it: when it can't, its icon is
    /// dimmed, the one look for that (<see cref="SlotLook.IsDimmed"/>). The one place of that decision in the interface,
    /// whoever controls the character: no item left, requirements not met or too little mana (<see cref="Check"/>) and a stun
    /// (<see cref="IsHeldByStun"/>). Requirements and mana are asked of the simulation's own rules (SkillRequirements and
    /// SkillLevelBlob.IsAffordable, which SkillUsability asks too), never written again here. A cooldown dims nothing: it has its
    /// own sweep. <c>default(SkillUseCheck)</c> is enough to call it.
    /// </summary>
    public readonly struct SkillUseCheck
    {
        /// <summary>
        /// What a character brings to its skills, read-only, for <see cref="Check"/> and the tooltips: what it holds and wears
        /// (nothing without equipment), how much farther it shoots (0 without stats) and what its working upgrades add to which
        /// skills (KnownUpgrades, the rule its swings start by) and which of them names each.
        /// </summary>
        /// <param name="assets">Says which upgrades give a new name: the baked content has no names.</param>
        public SkillUser UserOf(EntityManager entityManager, Entity character, ContentAssetIndex assets, ref ContentBlob content)
        {
            var gear = entityManager.HasBuffer<EquipmentSlot>(character)
                ? default(SkillRequirements).GearOf(entityManager.GetBuffer<EquipmentSlot>(character, true), ref content)
                : default;
            int shotRange = entityManager.HasComponent<FinalStats>(character) ? entityManager.GetComponentData<FinalStats>(character).Value.ShotRange : 0;
            var upgraded = default(FixedList512Bytes<UpgradedSkill>);
            if (entityManager.HasBuffer<KnownSkill>(character))
            {
                int classIndex = entityManager.HasComponent<Character>(character) ? content.FindClass(entityManager.GetComponentData<Character>(character).ClassId) : -1;
                AddUpgraded(entityManager.GetBuffer<KnownSkill>(character, true), gear, classIndex, assets, ref content, ref upgraded);
            }

            return new SkillUser(gear, shotRange, upgraded);
        }

        /// <summary>Whether a stun holds the character now, read-only; false in the hub, where it is no unit.</summary>
        public bool IsStunned(EntityManager entityManager, Entity character)
        {
            return entityManager.HasComponent<Stunned>(character) && entityManager.IsComponentEnabled<Stunned>(character);
        }

        /// <summary>
        /// Whether its user's stun keeps the skill from being used, a toggle from being switched. Never a passive one, which isn't used
        /// and gives what it gives all the while; nor one missing from the content, as in <see cref="Check"/>.
        /// </summary>
        /// <param name="isStunned">What <see cref="IsStunned"/> says of the user.</param>
        public bool IsHeldByStun(ref ContentBlob content, ContentId skill, bool isStunned)
        {
            int index = isStunned ? content.FindSkill(skill) : -1;
            return index >= 0 && !content.Skills[index].IsPassive;
        }

        /// <summary>What the character lacks for the skill, stunned or not.</summary>
        /// <param name="skill">The skill used: a consumable's use skill for a bar slot that holds one.</param>
        /// <param name="level">The level the character knows the skill at, whose mana cost counts.</param>
        /// <param name="item">The consumable the use takes one of; none for a skill.</param>
        /// <param name="count">How many of <paramref name="item"/> the character holds.</param>
        /// <param name="gear">What the character holds and wears (SkillRequirements.GearOf).</param>
        /// <param name="mana">The character's mana (CharacterMana): full in the hub, 0 for a fallen one.</param>
        public SkillAvailability Check(ref ContentBlob content, ContentId skill, int level, ContentId item, int count, GearTypes gear, int mana)
        {
            if (!item.IsNone && count <= 0)
            {
                return SkillAvailability.Blocked;
            }

            // A skill missing from content: the simulation says why at a use.
            int index = content.FindSkill(skill);
            if (index < 0)
            {
                return SkillAvailability.Usable;
            }

            ref var used = ref content.Skills[index];
            if (!default(SkillRequirements).AreMet(ref used, gear))
            {
                return SkillAvailability.Blocked;
            }

            return used.AtLevel(level).IsAffordable(mana) ? SkillAvailability.Usable : SkillAvailability.LacksMana;
        }

        /// <summary>
        /// Each skill the known upgrades add to, once, in the order they were learned. The list holds 31: with more of a
        /// character's skills upgraded, those past the 31st show their own values and names, while the simulation still counts
        /// the upgrade. Content that comes near that needs a bigger list here.
        /// </summary>
        private void AddUpgraded(DynamicBuffer<KnownSkill> known, GearTypes gear, int classIndex, ContentAssetIndex assets, ref ContentBlob content, ref FixedList512Bytes<UpgradedSkill> upgraded)
        {
            for (int i = 0; i < known.Length && upgraded.Length < upgraded.Capacity; i++)
            {
                int index = content.FindSkill(known[i].SkillId);
                var skill = index >= 0 ? content.Skills[index].UpgradedSkillId : default;
                if (skill.IsNone || IsListed(skill, upgraded))
                {
                    continue;
                }

                var bonus = default(KnownUpgrades).BonusOf(skill, known, gear, ref content);
                if (!bonus.IsNone)
                {
                    upgraded.Add(new UpgradedSkill { Skill = skill, Bonus = bonus, NamedBy = NamingUpgradeOf(skill, known, gear, classIndex, assets, ref content) });
                }
            }
        }

        /// <summary>
        /// Of the working upgrades of a skill that have a name for it, the one latest on the class's Learnable list, whatever the
        /// order they were learned in; one not on the list only without any that is (of two such, always the same one). None
        /// when no working upgrade has a name.
        /// </summary>
        /// <param name="classIndex">The character's class in the content; -1 for none.</param>
        private ContentId NamingUpgradeOf(ContentId skill, DynamicBuffer<KnownSkill> known, GearTypes gear, int classIndex, ContentAssetIndex assets, ref ContentBlob content)
        {
            var naming = default(ContentId);
            int namingPlace = -1;
            for (int i = 0; i < known.Length; i++)
            {
                var upgrade = known[i].SkillId;
                int index = content.FindSkill(upgrade);
                if (index < 0 || !default(KnownUpgrades).IsWorking(ref content.Skills[index], skill, gear) || assets.UpgradedName(upgrade).Length == 0)
                {
                    continue;
                }

                // -1 for one not on the list.
                int place = classIndex >= 0 ? content.Classes[classIndex].FindLearnable(upgrade) : -1;
                if (naming.IsNone || place > namingPlace || (place == namingPlace && upgrade.Value > naming.Value))
                {
                    naming = upgrade;
                    namingPlace = place;
                }
            }

            return naming;
        }

        private bool IsListed(ContentId skill, in FixedList512Bytes<UpgradedSkill> upgraded)
        {
            for (int i = 0; i < upgraded.Length; i++)
            {
                if (upgraded[i].Skill == skill)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
