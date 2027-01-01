using Pit.Sim.Content;
using Pit.Sim.Roster;
using Unity.Entities;

namespace Pit.Commands
{
    /// <summary>
    /// Character setup commands (skill bar, heal and mana thresholds, search distance, auto-attack and auto-loot settings,
    /// skills, look); invalid ones come back as CommandRejectedEvents.
    /// </summary>
    public interface ICharacterCommandSender
    {
        /// <summary>Puts a skill or an item into a skill-bar slot; both none clear it.</summary>
        void SetSkillBarSlot(Entity character, int slot, ContentId skillId, ContentId itemId, bool isLooped);

        /// <summary>Swaps two skill-bar slots with everything each holds; <paramref name="fromSeen"/> and <paramref name="toSeen"/> are what the player saw in them.</summary>
        void SwapSkillBarSlots(Entity character, int from, in SkillBarSlot fromSeen, int to, in SkillBarSlot toSeen);

        /// <summary>The HP percent (0…100) below which this character is healed: its potions, its heal skills and allies' group heals.</summary>
        void SetHealThreshold(Entity character, int percent);

        /// <summary>The mana percent (0…100) below which autobattle restores this character's mana: its potions, its own skills that restore mana and allies' ones.</summary>
        void SetManaThreshold(Entity character, int percent);

        /// <summary>How far from its body (edge distance) the character's autobattle looks for enemies and loot; clamped to the config's range.</summary>
        void SetSearchRadius(Entity character, float radius);

        /// <summary>Whether the character uses its basic attack without an attack order, on autobattle and under manual control.</summary>
        void SetAutoAttack(Entity character, bool isOn);

        /// <summary>Whether the character walks to loot on autobattle; what it passes it picks up either way.</summary>
        void SetAutoLoot(Entity character, bool isOn);

        /// <summary>Anywhere; pays the skill's gold and takes its book when the class entry asks for them: from the character's inventory first, from the stash only in the hub.</summary>
        void LearnSkill(Entity character, ContentId skillId);

        /// <summary>Anywhere; raises a known skill by one level, paying its next level's gold and book as learning does.</summary>
        void RaiseSkill(Entity character, ContentId skillId);

        /// <summary>Anywhere, whoever controls the character; switches a toggle skill on its bar on or off, never refused for mana; the last one sent wins.</summary>
        void SwitchToggle(Entity character, ContentId skillId, bool isOn);

        /// <summary>Anywhere; the whole look at once, of the content's options (no beard on a female body).</summary>
        void SetAppearance(Entity character, Appearance appearance);

        /// <summary>In the hub; the character is gone for good and what it carries and wears goes to the stash.</summary>
        void Dismiss(Entity character);
    }
}
