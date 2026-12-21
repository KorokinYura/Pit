using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Skills;
using Unity.Entities;

namespace Pit.UI.Common
{
    /// <summary>
    /// Whether a character can use a skill now, as the bottom bar and the skills window show it: when it can't, its icon is
    /// dimmed, the one look for that (<see cref="SlotLook.IsDimmed"/>). The one place of that decision in the interface,
    /// whoever controls the character: no item left, or requirements not met, asked of the simulation's own rule
    /// (SkillRequirements, which SkillUsability asks too), never written again here. A cooldown dims nothing: it has its
    /// own sweep. <c>default(SkillUseCheck)</c> is enough to call it.
    /// </summary>
    public readonly struct SkillUseCheck
    {
        /// <summary>What a character holds and wears, read-only, for <see cref="CanUse"/> and the tooltips; nothing for one without equipment.</summary>
        public GearTypes GearOf(EntityManager entityManager, Entity character, ref ContentBlob content)
        {
            return entityManager.HasBuffer<EquipmentSlot>(character)
                ? default(SkillRequirements).GearOf(entityManager.GetBuffer<EquipmentSlot>(character, true), ref content)
                : default;
        }

        /// <param name="skill">The skill used: a consumable's use skill for a bar slot that holds one.</param>
        /// <param name="item">The consumable the use takes one of; none for a skill.</param>
        /// <param name="count">How many of <paramref name="item"/> the character holds.</param>
        /// <param name="gear">What the character holds and wears (SkillRequirements.GearOf).</param>
        public bool CanUse(ref ContentBlob content, ContentId skill, ContentId item, int count, GearTypes gear)
        {
            if (!item.IsNone && count <= 0)
            {
                return false;
            }

            // A skill missing from content: the simulation says why at a use.
            int index = content.FindSkill(skill);
            return index < 0 || default(SkillRequirements).AreMet(ref content.Skills[index], gear);
        }
    }
}
