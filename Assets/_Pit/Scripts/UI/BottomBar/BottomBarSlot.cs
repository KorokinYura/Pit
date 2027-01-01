using System;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Pit.UI.Common;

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
        /// <summary>The whole seconds until it is ready, rounded up; 0 when it is.</summary>
        public readonly int SecondsLeft;
        /// <summary>How many of its item the inventory holds; 0 for a skill.</summary>
        public readonly int Count;
        /// <summary>What its user lacks for it (<see cref="SkillUseCheck"/>); a stun and cooling down are not in it.</summary>
        public readonly SkillAvailability Availability;
        /// <summary>Its user's stun keeps it from being used.</summary>
        public readonly bool IsStunned;
        /// <summary>
        /// Its skill's level, for its tooltip: the known level; for a consumable its use skill's only level, 1 (the item's
        /// EffectPriority is not a skill level); 0 for an empty slot.
        /// </summary>
        public readonly int SkillLevel;
        /// <summary>The toggle skill's state; None for anything else.</summary>
        public readonly ToggleState Toggle;

        public BottomBarSlot(ContentId skillId, ContentId itemId, bool isLooped, SkillRole role, float cooldownLeft, int secondsLeft, int count, SkillAvailability availability, bool isStunned, int skillLevel, ToggleState toggle)
        {
            SkillId = skillId;
            ItemId = itemId;
            IsLooped = isLooped;
            Role = role;
            CooldownLeft = cooldownLeft;
            SecondsLeft = secondsLeft;
            Count = count;
            Availability = availability;
            IsStunned = isStunned;
            SkillLevel = skillLevel;
            Toggle = toggle;
        }

        /// <summary>The slot as a command names it.</summary>
        public SkillBarSlot Content => new SkillBarSlot { SkillId = SkillId, ItemId = ItemId, IsLooped = IsLooped };

        /// <summary>False dims the slot.</summary>
        public bool CanBeUsed => !IsStunned && Availability == SkillAvailability.Usable;

        /// <summary>It would be used at once: cooled down, no stun, with what it needs in hand and the mana for it.</summary>
        public bool IsReady => SecondsLeft == 0 && CanBeUsed;

        /// <summary>Waiting for its cooldown or mana doesn't help: no item left, a stun or a requirement not met.</summary>
        public bool IsBlocked => IsStunned || Availability == SkillAvailability.Blocked;

        public bool IsEmpty => SkillId.IsNone && ItemId.IsNone;

        /// <summary>How long it still cools down, as the line over the bar says it.</summary>
        public string DescribeCooldown(string name)
        {
            return $"{name}: {SecondsLeft} s";
        }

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
                && SecondsLeft == other.SecondsLeft
                && Count == other.Count
                && Availability == other.Availability
                && IsStunned == other.IsStunned
                && SkillLevel == other.SkillLevel
                && Toggle == other.Toggle;
        }

        public override bool Equals(object? obj)
        {
            return obj is BottomBarSlot other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(HashCode.Combine(SkillId, ItemId, IsLooped, CooldownLeft, SecondsLeft, Count, CanBeUsed, SkillLevel), Toggle);
        }
    }
}
