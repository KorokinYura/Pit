using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Commands
{
    /// <summary>Character setup commands (skill bar, heal threshold, skills); invalid ones come back as CommandRejectedEvents.</summary>
    public interface ICharacterCommandSender
    {
        /// <summary>Puts a skill or an item into a skill-bar slot; both none clear it.</summary>
        void SetSkillBarSlot(Entity character, int slot, ContentId skillId, ContentId itemId, bool isLooped);

        /// <summary>The HP percent (0…100) below which this character is healed: its potions, its heal skills and allies' group heals.</summary>
        void SetHealThreshold(Entity character, int percent);

        /// <summary>In the hub only; pays the skill's gold and takes its book from the stash when the class entry asks for them.</summary>
        void LearnSkill(Entity character, ContentId skillId);
    }
}
