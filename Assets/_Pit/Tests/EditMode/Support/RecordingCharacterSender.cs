using System.Collections.Generic;
using Pit.Commands;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Unity.Entities;

namespace Pit.Tests.Support
{
    /// <summary>An <see cref="ICharacterCommandSender"/> that only writes down what it was asked to send, in order.</summary>
    public sealed class RecordingCharacterSender : ICharacterCommandSender
    {
        public List<SentSlot> Sent { get; } = new List<SentSlot>();

        public List<SentSwap> Swaps { get; } = new List<SentSwap>();

        public List<(Entity Character, int Percent)> HealThresholds { get; } = new List<(Entity Character, int Percent)>();

        public List<(Entity Character, int Percent)> ManaThresholds { get; } = new List<(Entity Character, int Percent)>();

        public List<(Entity Character, float Radius)> SearchRadii { get; } = new List<(Entity Character, float Radius)>();

        public List<(Entity Character, bool IsOn)> AutoAttacks { get; } = new List<(Entity Character, bool IsOn)>();

        public List<(Entity Character, bool IsOn)> AutoLoots { get; } = new List<(Entity Character, bool IsOn)>();

        public List<(Entity Character, ContentId Skill)> Learned { get; } = new List<(Entity Character, ContentId Skill)>();

        public List<(Entity Character, ContentId Skill)> Raised { get; } = new List<(Entity Character, ContentId Skill)>();

        public List<(Entity Character, ContentId Skill, bool IsOn)> Switched { get; } = new List<(Entity Character, ContentId Skill, bool IsOn)>();

        public List<(Entity Character, Appearance Look)> Looks { get; } = new List<(Entity Character, Appearance Look)>();

        public List<Entity> Dismissed { get; } = new List<Entity>();

        public void SetSkillBarSlot(Entity character, int slot, ContentId skillId, ContentId itemId, bool isLooped)
        {
            Sent.Add(new SentSlot(character, slot, skillId, itemId, isLooped));
        }

        public void SwapSkillBarSlots(Entity character, int from, in SkillBarSlot fromSeen, int to, in SkillBarSlot toSeen)
        {
            Swaps.Add(new SentSwap(character, from, fromSeen, to, toSeen));
        }

        public void SetHealThreshold(Entity character, int percent)
        {
            HealThresholds.Add((character, percent));
        }

        public void SetManaThreshold(Entity character, int percent)
        {
            ManaThresholds.Add((character, percent));
        }

        public void SetSearchRadius(Entity character, float radius)
        {
            SearchRadii.Add((character, radius));
        }

        public void SetAutoAttack(Entity character, bool isOn)
        {
            AutoAttacks.Add((character, isOn));
        }

        public void SetAutoLoot(Entity character, bool isOn)
        {
            AutoLoots.Add((character, isOn));
        }

        public void LearnSkill(Entity character, ContentId skillId)
        {
            Learned.Add((character, skillId));
        }

        public void RaiseSkill(Entity character, ContentId skillId)
        {
            Raised.Add((character, skillId));
        }

        public void SwitchToggle(Entity character, ContentId skillId, bool isOn)
        {
            Switched.Add((character, skillId, isOn));
        }

        public void Dismiss(Entity character)
        {
            Dismissed.Add(character);
        }

        public void SetAppearance(Entity character, Appearance appearance)
        {
            Looks.Add((character, appearance));
        }
    }
}
