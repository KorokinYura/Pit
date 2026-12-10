using System.Collections.Generic;
using Pit.Sim.Roster;
using Unity.Entities;

namespace Pit.DevTools
{
    /// <summary>One group as the debug panel shows it.</summary>
    public sealed class GroupRow : IEntityRow
    {
        public GroupRow(Entity entity, string name, IReadOnlyList<string> memberNames, string place, bool isInLocation, bool hasDead, bool isWatched, GroupTargetMode targetMode)
        {
            TargetMode = targetMode;
            Entity = entity;
            Name = name;
            MemberNames = memberNames;
            Place = place;
            IsInLocation = isInLocation;
            HasDead = hasDead;
            IsWatched = isWatched;
        }

        public Entity Entity { get; }

        public string Name { get; }

        /// <summary>In the group's member order; a dead (fallen) member's name is followed by " (dead)".</summary>
        public IReadOnlyList<string> MemberNames { get; }

        /// <summary>"hub" or the location's key.</summary>
        public string Place { get; }

        public bool IsInLocation { get; }

        /// <summary>At least one member is dead (fallen).</summary>
        public bool HasDead { get; }

        public bool IsWatched { get; }

        public GroupTargetMode TargetMode { get; }
    }
}
