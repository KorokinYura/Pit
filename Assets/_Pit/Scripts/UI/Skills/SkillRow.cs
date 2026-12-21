using System;
using Pit.Sim.Content;

namespace Pit.UI.Skills
{
    /// <summary>One skill of a character's class, and where the character stands with it.</summary>
    public readonly struct SkillRow : IEquatable<SkillRow>
    {
        /// <summary>A <see cref="StashCount"/> of a character that isn't in the hub: the stash is out of its reach.</summary>
        public const int NoStash = -1;

        public readonly ContentId Skill;
        public readonly bool IsPassive;
        public readonly bool IsKnown;
        /// <summary>Known, and nothing stops its use now (SkillUseCheck): false dims its icon. A passive one then gives what it gives.</summary>
        public readonly bool CanBeUsed;
        /// <summary>Not known yet, and the class can learn it: the fields after it are what it takes.</summary>
        public readonly bool IsLearnable;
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

        /// <param name="canBeUsed">Whether nothing stops its use now; a skill not known can't be used anyway.</param>
        public SkillRow(ContentId skill, bool isPassive, bool isKnown, bool canBeUsed) : this()
        {
            Skill = skill;
            IsPassive = isPassive;
            IsKnown = isKnown;
            CanBeUsed = isKnown && canBeUsed;
        }

        /// <summary>A skill not known yet, that the class can learn.</summary>
        public SkillRow(ContentId skill, bool isPassive, in LearnableSkillBlob needs, int level, long gold, int bookCount, int stashCount) : this()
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

        public bool HasBook => Book.IsNone || BookCount > 0 || StashCount > 0;

        public bool HasEverything => IsLearnable && HasLevel && HasGold && HasBook;

        /// <summary>Goes on the skill bar.</summary>
        public bool IsUsable => IsKnown && !IsPassive;

        public bool Equals(SkillRow other)
        {
            return Skill == other.Skill
                && IsPassive == other.IsPassive
                && IsKnown == other.IsKnown
                && CanBeUsed == other.CanBeUsed
                && IsLearnable == other.IsLearnable
                && Level == other.Level
                && Gold == other.Gold
                && Book == other.Book
                && BookCount == other.BookCount
                && StashCount == other.StashCount
                && HasLevel == other.HasLevel
                && HasGold == other.HasGold;
        }

        public override bool Equals(object? obj)
        {
            return obj is SkillRow other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Skill, IsKnown, CanBeUsed, IsLearnable, BookCount, StashCount, HasLevel, HasGold);
        }
    }
}
