using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Roster
{
    /// <summary>What a skill bar slot may hold, by content; whether the character knows the skill is checked apart.</summary>
    public struct SkillBarFit
    {
        /// <summary>An active skill: a passive one works on its own and is never used from the bar.</summary>
        public bool CanHoldSkill(BlobAssetReference<ContentBlob> content, ContentId skillId)
        {
            int skillIndex = content.Value.FindSkill(skillId);
            return skillIndex >= 0 && !content.Value.Skills[skillIndex].IsPassive;
        }

        /// <summary>Only a consumable item.</summary>
        public bool CanHoldItem(BlobAssetReference<ContentBlob> content, ContentId itemId)
        {
            int itemIndex = content.Value.FindItem(itemId);
            return itemIndex >= 0 && content.Value.Items[itemIndex].Kind == ItemKind.Consumable;
        }
    }
}
