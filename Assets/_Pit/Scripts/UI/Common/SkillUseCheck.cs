using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Unity.Entities;

namespace Pit.UI.Common
{
    /// <summary>
    /// Whether a character can use a skill now, as the bottom bar and the skills window show it: when it can't, its icon is
    /// dimmed, the one look for that (<see cref="SlotLook.IsDimmed"/>). The one place of that decision in the interface,
    /// whoever controls the character: no item left, requirements not met or too little mana, the last two asked of the
    /// simulation's own rules (SkillRequirements and SkillLevelBlob.IsAffordable, which SkillUsability asks too), never
    /// written again here. A cooldown dims nothing: it has its own sweep. <c>default(SkillUseCheck)</c> is enough to call it.
    /// </summary>
    public readonly struct SkillUseCheck
    {
        /// <summary>
        /// What a character brings to its skills, read-only, for <see cref="Check"/> and the tooltips: what it holds and wears
        /// (nothing without equipment) and how much farther it shoots (0 without stats).
        /// </summary>
        public SkillUser UserOf(EntityManager entityManager, Entity character, ref ContentBlob content)
        {
            var gear = entityManager.HasBuffer<EquipmentSlot>(character)
                ? default(SkillRequirements).GearOf(entityManager.GetBuffer<EquipmentSlot>(character, true), ref content)
                : default;
            int shotRange = entityManager.HasComponent<FinalStats>(character) ? entityManager.GetComponentData<FinalStats>(character).Value.ShotRange : 0;
            return new SkillUser(gear, shotRange);
        }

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
    }
}
