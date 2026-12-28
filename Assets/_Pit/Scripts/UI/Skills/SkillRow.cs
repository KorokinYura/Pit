using System;
using Pit.Sim.Content;
using Pit.Sim.Skills;
using Pit.UI.Common;

namespace Pit.UI.Skills
{
    /// <summary>
    /// One skill of a character's class, or one it knows besides, and where the character stands with it: a skill not known
    /// with what learning it takes, or a known one with its level and, below its maximum, what raising it to the next level
    /// takes.
    /// </summary>
    public readonly struct SkillRow : IEquatable<SkillRow>
    {
        /// <summary>A <see cref="StashCount"/> of a character that isn't in the hub: the stash is out of its reach.</summary>
        public const int NoStash = -1;

        public readonly ContentId Skill;
        public readonly bool IsPassive;
        public readonly bool IsKnown;
        /// <summary>What the character lacks for a known skill (<see cref="SkillUseCheck"/>), a stun not in it; Blocked for one not known.</summary>
        public readonly SkillAvailability Availability;
        /// <summary>The character's stun keeps a known skill from being used.</summary>
        public readonly bool IsStunned;
        /// <summary>Not known yet, and the class can learn it: the needs below are what learning it takes.</summary>
        public readonly bool IsLearnable;
        /// <summary>The character's level the needs ask for.</summary>
        public readonly int Level;
        /// <summary>0 for none.</summary>
        public readonly int Gold;
        /// <summary>None for none.</summary>
        public readonly ContentId Book;
        /// <summary>How many the character has.</summary>
        public readonly int BookCount;
        /// <summary>How many the stash has, or <see cref="NoStash"/>.</summary>
        public readonly int StashCount;
        public readonly bool HasLevel;
        public readonly bool HasGold;
        /// <summary>Known and below its maximum level: the needs above are what raising it to the next level takes.</summary>
        public readonly bool IsRaisable;
        /// <summary>The level the skill is known at, within 1…<see cref="MaxLevel"/> (KnownLevels); 0 for a skill not known.</summary>
        public readonly int SkillLevel;
        /// <summary>The skill's highest level; 0 for a skill not known.</summary>
        public readonly int MaxLevel;

        /// <summary>A skill not known, which the class can't learn either.</summary>
        public SkillRow(ContentId skill, bool isPassive) : this()
        {
            Skill = skill;
            IsPassive = isPassive;
        }

        /// <summary>A known skill at its level; below its maximum, with what raising it to the next level takes.</summary>
        /// <param name="next">The next level's needs; read only below the maximum.</param>
        public SkillRow(ContentId skill, bool isPassive, SkillAvailability availability, bool isStunned, int skillLevel, int maxLevel, in SkillNeedsBlob next, int level, long gold, int bookCount, int stashCount) : this()
        {
            Skill = skill;
            IsPassive = isPassive;
            IsKnown = true;
            Availability = availability;
            IsStunned = isStunned;
            SkillLevel = skillLevel;
            MaxLevel = maxLevel;
            IsRaisable = skillLevel < maxLevel;
            if (!IsRaisable)
            {
                return;
            }

            Level = next.Level;
            Gold = next.GoldCost;
            Book = next.BookItemId;
            BookCount = bookCount;
            StashCount = stashCount;
            HasLevel = level >= next.Level;
            HasGold = gold >= next.GoldCost;
        }

        /// <summary>A skill not known yet, that the class can learn.</summary>
        public SkillRow(ContentId skill, bool isPassive, in SkillNeedsBlob needs, int level, long gold, int bookCount, int stashCount) : this()
        {
            Skill = skill;
            IsPassive = isPassive;
            IsLearnable = true;
            Level = needs.Level;
            Gold = needs.GoldCost;
            Book = needs.BookItemId;
            BookCount = bookCount;
            StashCount = stashCount;
            HasLevel = level >= needs.Level;
            HasGold = gold >= needs.GoldCost;
        }

        /// <summary>Known, and nothing stops its use now: false dims its icon. A passive one then gives what it gives.</summary>
        public bool CanBeUsed => !IsStunned && Availability == SkillAvailability.Usable;

        public bool HasBook => Book.IsNone || BookCount >= SkillPurchase.BooksNeeded || StashCount >= SkillPurchase.BooksNeeded;

        /// <summary>Learning it or raising it takes nothing the character lacks.</summary>
        public bool HasEverything => (IsLearnable || IsRaisable) && HasLevel && HasGold && HasBook;

        /// <summary>Goes on the skill bar.</summary>
        public bool IsUsable => IsKnown && !IsPassive;

        public bool Equals(SkillRow other)
        {
            return Skill == other.Skill
                && IsPassive == other.IsPassive
                && IsKnown == other.IsKnown
                && Availability == other.Availability
                && IsStunned == other.IsStunned
                && IsLearnable == other.IsLearnable
                && Level == other.Level
                && Gold == other.Gold
                && Book == other.Book
                && BookCount == other.BookCount
                && StashCount == other.StashCount
                && HasLevel == other.HasLevel
                && HasGold == other.HasGold
                && IsRaisable == other.IsRaisable
                && SkillLevel == other.SkillLevel
                && MaxLevel == other.MaxLevel;
        }

        public override bool Equals(object? obj)
        {
            return obj is SkillRow other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Skill, IsKnown, Availability, IsLearnable, IsRaisable, SkillLevel, BookCount, StashCount);
        }
    }
}
