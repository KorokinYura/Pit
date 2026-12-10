using System;
using System.Collections.Generic;
using Pit.Commands;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Unity.Entities;

namespace Pit.Tests.Support
{
    /// <summary>An <see cref="ICharacterCommandSender"/> that only writes down the skill bar changes it was asked to send, in order.</summary>
    public sealed class RecordingCharacterSender : ICharacterCommandSender
    {
        public List<SentSlot> Sent { get; } = new List<SentSlot>();

        public List<SentSwap> Swaps { get; } = new List<SentSwap>();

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
            throw new NotSupportedException();
        }

        public void SetSearchRadius(Entity character, float radius)
        {
            throw new NotSupportedException();
        }

        public void LearnSkill(Entity character, ContentId skillId)
        {
            throw new NotSupportedException();
        }

        public void SetAppearance(Entity character, Appearance appearance)
        {
            throw new NotSupportedException();
        }
    }
}
