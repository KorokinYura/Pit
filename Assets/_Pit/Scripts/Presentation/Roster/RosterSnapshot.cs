using System;
using System.Collections.Generic;
using Unity.Entities;

namespace Pit.Presentation.Roster
{
    /// <summary>
    /// The player's groups and the characters without one. <see cref="RosterReader"/> fills a spare one and swaps it in,
    /// then reuses the old one: don't keep a reference past the frame.
    /// </summary>
    public sealed class RosterSnapshot
    {
        /// <summary>By PersistentId.</summary>
        public List<RosterGroup> Groups { get; } = new List<RosterGroup>();

        /// <summary>Every group's members, group after group, each group's in its own order.</summary>
        public List<RosterCharacter> Members { get; } = new List<RosterCharacter>();

        /// <summary>The characters without a group, by PersistentId.</summary>
        public List<RosterCharacter> Pool { get; } = new List<RosterCharacter>();

        /// <summary>How many characters are in groups.</summary>
        public int ActiveCount => Members.Count;

        /// <summary>How many characters may be in groups.</summary>
        public int ActiveLimit { get; set; }

        public RosterCharacter MemberOf(in RosterGroup group, int index)
        {
            return Members[group.FirstMember + index];
        }

        public bool TryFindGroup(Entity entity, out RosterGroup found)
        {
            for (int i = 0; i < Groups.Count; i++)
            {
                if (Groups[i].Group == entity)
                {
                    found = Groups[i];
                    return true;
                }
            }

            found = default;
            return false;
        }

        public void Clear()
        {
            Groups.Clear();
            Members.Clear();
            Pool.Clear();
            ActiveLimit = 0;
        }

        public bool IsSameAs(RosterSnapshot other)
        {
            return ActiveLimit == other.ActiveLimit
                && IsSame(Groups, other.Groups)
                && IsSame(Members, other.Members)
                && IsSame(Pool, other.Pool);
        }

        private bool IsSame<T>(List<T> list, List<T> other) where T : struct, IEquatable<T>
        {
            if (list.Count != other.Count)
            {
                return false;
            }

            for (int i = 0; i < list.Count; i++)
            {
                if (!list[i].Equals(other[i]))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
