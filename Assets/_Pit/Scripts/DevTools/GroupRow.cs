using System.Collections.Generic;
using Unity.Entities;

namespace Pit.DevTools
{
    /// <summary>One group as the debug panel shows it.</summary>
    public sealed class GroupRow : IEntityRow
    {
        public GroupRow(Entity entity, string name, IReadOnlyList<string> memberNames, string place, bool isWatched)
        {
            Entity = entity;
            Name = name;
            MemberNames = memberNames;
            Place = place;
            IsWatched = isWatched;
        }

        public Entity Entity { get; }

        public string Name { get; }

        /// <summary>In the group's member order; a dead (fallen) member's name is followed by " (dead)".</summary>
        public IReadOnlyList<string> MemberNames { get; }

        /// <summary>"hub" or the location's key.</summary>
        public string Place { get; }

        public bool IsWatched { get; }
    }
}
