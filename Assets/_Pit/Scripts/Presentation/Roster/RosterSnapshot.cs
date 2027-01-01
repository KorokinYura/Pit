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
        private readonly List<RosterGroup> _groups = new List<RosterGroup>();
        private readonly List<RosterCharacter> _members = new List<RosterCharacter>();
        private readonly List<RosterEffect> _effects = new List<RosterEffect>();
        private readonly List<RosterCharacter> _pool = new List<RosterCharacter>();

        /// <summary>By PersistentId.</summary>
        public IReadOnlyList<RosterGroup> Groups => _groups;

        /// <summary>Every group's members, group after group, each group's in its own order.</summary>
        public IReadOnlyList<RosterCharacter> Members => _members;

        /// <summary>Every member's effects, member after member.</summary>
        public IReadOnlyList<RosterEffect> Effects => _effects;

        /// <summary>The characters without a group, by PersistentId.</summary>
        public IReadOnlyList<RosterCharacter> Pool => _pool;

        /// <summary>
        /// How many characters exist, dead ones too: the groups' members and the pool. The simulation's hire counts every
        /// Character entity (HireCharacterSystem), and each has a group or is in the pool, so this is its count.
        /// </summary>
        public int CharacterCount => _members.Count + _pool.Count;

        /// <summary>How many characters are in groups.</summary>
        public int ActiveCount => _members.Count;

        /// <summary>How many characters may be in groups.</summary>
        public int ActiveLimit { get; internal set; }

        /// <summary>The player's gold.</summary>
        public long Gold { get; internal set; }

        /// <summary>The wallet's free hires, without the economy's own.</summary>
        public int FreeHires { get; internal set; }

        /// <summary>How many characters were ever hired, the dismissed too: what a hire's price counts.</summary>
        public int HiredCount { get; internal set; }

        /// <summary>How many characters the player may have at all (SimConfig.CharacterLimit).</summary>
        public int CharacterLimit { get; internal set; }

        public RosterCharacter MemberOf(in RosterGroup group, int index)
        {
            return _members[group.FirstMember + index];
        }

        public RosterEffect EffectOf(in RosterCharacter member, int index)
        {
            return _effects[member.FirstEffect + index];
        }

        public bool TryFindGroup(Entity entity, out RosterGroup found)
        {
            for (int i = 0; i < _groups.Count; i++)
            {
                if (_groups[i].Group == entity)
                {
                    found = _groups[i];
                    return true;
                }
            }

            found = default;
            return false;
        }

        /// <summary>A member of any group, with its group.</summary>
        public bool TryFindMember(Entity character, out RosterGroup group, out RosterCharacter member)
        {
            for (int i = 0; i < _groups.Count; i++)
            {
                group = _groups[i];
                for (int k = 0; k < group.MemberCount; k++)
                {
                    member = MemberOf(group, k);
                    if (member.Character == character)
                    {
                        return true;
                    }
                }
            }

            group = default;
            member = default;
            return false;
        }

        /// <summary>A member of any group, or one of the pool.</summary>
        public bool TryFindCharacter(Entity entity, out RosterCharacter found)
        {
            return TryFind(_members, entity, out found) || TryFind(_pool, entity, out found);
        }

        /// <summary>Not out in a location with its group.</summary>
        public bool IsInHub(Entity character)
        {
            return !TryFindMember(character, out var group, out _) || group.IsInHub;
        }

        /// <summary>
        /// A living character not out in a location: one that can take a hub action (a buy into its bag, a stash item sent to
        /// it). False for none.
        /// </summary>
        public bool TryFindLivingInHub(Entity character, out RosterCharacter found)
        {
            return TryFindCharacter(character, out found) && !found.IsDead && IsInHub(character);
        }

        /// <summary>
        /// The living characters not out in a location, in the roster's order: the hub groups' members, then the pool. Fills
        /// the caller's list, cleared first, so a kept list allocates nothing once it is large enough.
        /// </summary>
        public void LivingInHub(List<RosterCharacter> into)
        {
            into.Clear();
            for (int i = 0; i < _groups.Count; i++)
            {
                var group = _groups[i];
                if (group.IsInHub)
                {
                    AddLiving(_members, group.FirstMember, group.MemberCount, into);
                }
            }

            AddLiving(_pool, 0, _pool.Count, into);
        }

        public bool HasDead(in RosterGroup group)
        {
            for (int i = 0; i < group.MemberCount; i++)
            {
                if (MemberOf(group, i).IsDead)
                {
                    return true;
                }
            }

            return false;
        }

        internal void AddGroup(in RosterGroup group)
        {
            _groups.Add(group);
        }

        internal void AddMember(in RosterCharacter member)
        {
            _members.Add(member);
        }

        internal void AddEffect(in RosterEffect effect)
        {
            _effects.Add(effect);
        }

        internal void AddToPool(in RosterCharacter character)
        {
            _pool.Add(character);
        }

        internal void Clear()
        {
            _groups.Clear();
            _members.Clear();
            _effects.Clear();
            _pool.Clear();
            ActiveLimit = 0;
            Gold = 0;
            FreeHires = 0;
            HiredCount = 0;
            CharacterLimit = 0;
        }

        public bool IsSameAs(RosterSnapshot other)
        {
            return ActiveLimit == other.ActiveLimit
                && Gold == other.Gold
                && FreeHires == other.FreeHires
                && HiredCount == other.HiredCount
                && CharacterLimit == other.CharacterLimit
                && IsSame(_groups, other._groups)
                && IsSame(_members, other._members)
                && IsSame(_effects, other._effects)
                && IsSame(_pool, other._pool);
        }

        private void AddLiving(List<RosterCharacter> characters, int first, int count, List<RosterCharacter> into)
        {
            for (int i = first; i < first + count; i++)
            {
                if (!characters[i].IsDead)
                {
                    into.Add(characters[i]);
                }
            }
        }

        private bool TryFind(List<RosterCharacter> characters, Entity entity, out RosterCharacter found)
        {
            for (int i = 0; i < characters.Count; i++)
            {
                if (characters[i].Character == entity)
                {
                    found = characters[i];
                    return true;
                }
            }

            found = default;
            return false;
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
