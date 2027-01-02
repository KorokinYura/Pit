using System.Collections.Generic;
using Pit.Presentation.Items;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Unity.Entities;

namespace Pit.Presentation.Roster
{
    /// <summary>
    /// How many keys a group has for each boss location it can be sent to, counted by the rule an entry takes one by
    /// (<see cref="BossKeys"/>): read-only, with no allocation once warm. The stash and the bags are walked again only when what they
    /// hold, who is in the group, who of them is dead or which locations are open may have changed.
    /// </summary>
    public sealed class KeyCounts
    {
        private readonly EntityManager _entityManager;
        private readonly SendableLocations _locations;
        private readonly StashSlotsVersion _stash;
        private readonly InventorySlotsVersion _bags;
        private readonly Dictionary<ContentId, int> _counts = new Dictionary<ContentId, int>();
        // What the counts were made from, the stash first, and what a read finds now.
        private List<Source> _counted = new List<Source>();
        private List<Source> _found = new List<Source>();
        private uint _countedLocations;
        // A count made while a version was the world's current one may miss a later write in that same version.
        private bool _isSure;

        public KeyCounts(World world, SendableLocations locations)
        {
            _entityManager = world.EntityManager;
            _locations = locations;
            _stash = new StashSlotsVersion(_entityManager);
            _bags = new InventorySlotsVersion(_entityManager);
        }

        /// <summary>Grows when a count changes.</summary>
        public uint Version { get; private set; }

        /// <summary>For the group read last; 0 for anything that is no key of a location in the list.</summary>
        public int Of(ContentId key)
        {
            return _counts.TryGetValue(key, out int count) ? count : 0;
        }

        /// <summary>Counts for this group if something may have changed since the last count; for a group that is gone, nothing.</summary>
        public void Read(Entity group)
        {
            if (!_entityManager.HasBuffer<GroupMemberEntry>(group) || !_stash.TryRead(out var stash, out uint stashVersion))
            {
                return;
            }

            bool isSure = !_stash.IsCurrent(stashVersion);
            _found.Clear();
            _found.Add(new Source(stash, stashVersion, false));
            var members = _entityManager.GetBuffer<GroupMemberEntry>(group, true);
            for (int i = 0; i < members.Length; i++)
            {
                var member = members[i].Character;
                uint version = _bags.Read(member);
                isSure &= !_bags.IsCurrent(version);
                _found.Add(new Source(member, version, _entityManager.IsComponentEnabled<Fallen>(member)));
            }

            uint locations = _locations.Version;
            if (_isSure && locations == _countedLocations && AreCounted())
            {
                return;
            }

            (_counted, _found) = (_found, _counted);
            _countedLocations = locations;
            _isSure = isSure;
            Count(group, new BossKeys(_entityManager, stash));
        }

        private void Count(Entity group, BossKeys keys)
        {
            var locations = _locations.All;
            for (int i = 0; i < locations.Count; i++)
            {
                if (!locations[i].NeedsKey)
                {
                    continue;
                }

                var key = locations[i].KeyId;
                int count = keys.CountFor(group, key);
                if (!_counts.TryGetValue(key, out int known) || known != count)
                {
                    _counts[key] = count;
                    Version++;
                }
            }
        }

        private bool AreCounted()
        {
            if (_found.Count != _counted.Count)
            {
                return false;
            }

            for (int i = 0; i < _found.Count; i++)
            {
                if (!_found[i].IsSameAs(_counted[i]))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>The stash or a member's bag, as it was read.</summary>
        private readonly struct Source
        {
            private readonly Entity _owner;
            private readonly uint _version;
            private readonly bool _isFallen;

            public Source(Entity owner, uint version, bool isFallen)
            {
                _owner = owner;
                _version = version;
                _isFallen = isFallen;
            }

            public bool IsSameAs(in Source other)
            {
                return _owner == other._owner && _version == other._version && _isFallen == other._isFallen;
            }
        }
    }
}
