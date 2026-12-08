using System.Collections.Generic;
using Pit.Sim.Roster;
using Unity.Entities;

namespace Pit.DevTools
{
    /// <summary>One group as the debug panel shows it.</summary>
    public sealed class GroupRow : IEntityRow
    {
        public GroupRow(Entity entity, IReadOnlyList<string> memberNames, string place, bool isInLocation, bool hasFallen, bool isWatched, GroupTargetMode targetMode)
        {
            TargetMode = targetMode;
            Entity = entity;
            MemberNames = memberNames;
            Place = place;
            IsInLocation = isInLocation;
            HasFallen = hasFallen;
            IsWatched = isWatched;
        }

        public Entity Entity { get; }

        /// <summary>In the group's member order; a fallen member's name is followed by " (fallen)".</summary>
        public IReadOnlyList<string> MemberNames { get; }

        /// <summary>"hub" or the location's key.</summary>
        public string Place { get; }

        public bool IsInLocation { get; }

        /// <summary>At least one member is fallen.</summary>
        public bool HasFallen { get; }

        public bool IsWatched { get; }

        public GroupTargetMode TargetMode { get; }
    }
}
