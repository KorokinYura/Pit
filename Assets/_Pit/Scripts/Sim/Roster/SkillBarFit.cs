using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Roster
{
    /// <summary>
    /// What a skill bar slot may hold and loop, by content (whether the character knows the skill is checked apart), and
    /// whether a bar holds a skill.
    /// </summary>
    public struct SkillBarFit
    {
        /// <summary>Why a toggle isn't looped, said by SetSkillBarSlotSystem's refusal and by the bottom bar, which sends no such request.</summary>
        public const string ToggleLooped = "A toggle can't be looped.";

        /// <summary>An active skill: a passive one works on its own and is never used from the bar.</summary>
        public bool CanHoldSkill(BlobAssetReference<ContentBlob> content, ContentId skillId)
        {
            int skillIndex = content.Value.FindSkill(skillId);
            return skillIndex >= 0 && !content.Value.Skills[skillIndex].IsPassive;
        }

        /// <summary>
        /// Everything a slot may hold but a toggle, which only the player switches: autobattle never does. An item's slot asks
        /// with no skill.
        /// </summary>
        public bool CanLoop(BlobAssetReference<ContentBlob> content, ContentId skillId)
        {
            int skillIndex = content.Value.FindSkill(skillId);
            return skillIndex < 0 || !content.Value.Skills[skillIndex].IsToggle;
        }

        /// <summary>
        /// Whether the skill is on any slot of the bar. A toggle is switched on only while it is (SwitchToggleSystem,
        /// SetSkillBarSlotSystem, the loader): its slot is the player's only way to switch it off.
        /// </summary>
        public bool Holds(DynamicBuffer<SkillBarSlot> bar, ContentId skillId)
        {
            for (int slot = 0; slot < bar.Length; slot++)
            {
                if (bar[slot].SkillId == skillId)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Only a consumable item.</summary>
        public bool CanHoldItem(BlobAssetReference<ContentBlob> content, ContentId itemId)
        {
            int itemIndex = content.Value.FindItem(itemId);
            return itemIndex >= 0 && content.Value.Items[itemIndex].Kind == ItemKind.Consumable;
        }
    }
}
