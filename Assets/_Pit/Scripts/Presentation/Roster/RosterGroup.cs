using System;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Presentation.Roster
{
    /// <summary>One group as the interface lists it; <see cref="RosterSnapshot.MemberOf"/> gives its members.</summary>
    public readonly struct RosterGroup : IEquatable<RosterGroup>
    {
        private const string HubName = "Village";

        public readonly Entity Group;
        /// <summary>The group's PersistentId.</summary>
        public readonly ulong Id;
        public readonly FixedString32Bytes Name;
        /// <summary>None while it is in the hub.</summary>
        public readonly ContentId LocationId;
        /// <summary>The location's display name; empty while it is in the hub.</summary>
        public readonly string LocationName;
        public readonly bool IsInBossLocation;
        public readonly bool InCombat;
        public readonly GroupTargetMode Mode;
        /// <summary>A Rejoin would bring a fallen member back; never in a boss location.</summary>
        public readonly bool CanRejoin;
        public readonly int MemberCount;
        /// <summary>Index of its first member in <see cref="RosterSnapshot.Members"/>.</summary>
        public readonly int FirstMember;

        public RosterGroup(Entity group, ulong id, in FixedString32Bytes name, ContentId locationId, string locationName, bool isInBossLocation, bool inCombat, GroupTargetMode mode, bool canRejoin, int firstMember, int memberCount)
        {
            Group = group;
            Id = id;
            Name = name;
            LocationId = locationId;
            LocationName = locationName;
            IsInBossLocation = isInBossLocation;
            InCombat = inCombat;
            Mode = mode;
            CanRejoin = canRejoin;
            FirstMember = firstMember;
            MemberCount = memberCount;
        }

        public bool IsInHub => LocationId.IsNone;

        /// <summary>Where it is, as the interface says it: the hub or the location's display name.</summary>
        public string PlaceName => IsInHub ? HubName : LocationName;

        public bool Equals(RosterGroup other)
        {
            return Group == other.Group
                && Id == other.Id
                && Name == other.Name
                && LocationId == other.LocationId
                && LocationName == other.LocationName
                && IsInBossLocation == other.IsInBossLocation
                && InCombat == other.InCombat
                && Mode == other.Mode
                && CanRejoin == other.CanRejoin
                && FirstMember == other.FirstMember
                && MemberCount == other.MemberCount;
        }

        public override bool Equals(object? obj)
        {
            return obj is RosterGroup other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Group, Id, LocationId, InCombat, Mode, CanRejoin, FirstMember, MemberCount);
        }
    }
}
