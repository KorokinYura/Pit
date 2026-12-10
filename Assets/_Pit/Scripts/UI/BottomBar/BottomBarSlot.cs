using System;
using Pit.Sim.Content;

namespace Pit.UI.BottomBar
{
    /// <summary>One skill bar slot as the bar shows it.</summary>
    public readonly struct BottomBarSlot : IEquatable<BottomBarSlot>
    {
        public readonly ContentId SkillId;
        public readonly ContentId ItemId;
        public readonly bool IsLooped;
        public readonly SkillRole Role;
        /// <summary>The share of the cooldown left: 1 just used, 0 ready.</summary>
        public readonly float CooldownLeft;
        /// <summary>How many of its item the inventory holds; 0 for a skill.</summary>
        public readonly int Count;
        public readonly bool IsUsableByHand;

        public BottomBarSlot(ContentId skillId, ContentId itemId, bool isLooped, SkillRole role, float cooldownLeft, int count, bool isUsableByHand)
        {
            SkillId = skillId;
            ItemId = itemId;
            IsLooped = isLooped;
            Role = role;
            CooldownLeft = cooldownLeft;
            Count = count;
            IsUsableByHand = isUsableByHand;
        }

        public bool IsEmpty => SkillId.IsNone && ItemId.IsNone;

        public bool HoldsSameAs(in BottomBarSlot other)
        {
            return SkillId == other.SkillId && ItemId == other.ItemId;
        }

        public bool Equals(BottomBarSlot other)
        {
            return HoldsSameAs(other)
                && IsLooped == other.IsLooped
                && Role == other.Role
                && CooldownLeft == other.CooldownLeft
                && Count == other.Count
                && IsUsableByHand == other.IsUsableByHand;
        }

        public override bool Equals(object? obj)
        {
            return obj is BottomBarSlot other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(SkillId, ItemId, IsLooped, CooldownLeft, Count, IsUsableByHand);
        }
    }
}
