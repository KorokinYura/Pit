using System;
using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Presentation.Items
{
    /// <summary>What a slot of a container holds. The default value is an empty slot.</summary>
    public readonly struct SlotItem : IEquatable<SlotItem>
    {
        public readonly ContentId Id;
        public readonly int Count;
        /// <summary>The upgraded item's instance; <see cref="Entity.Null"/> for a stack or a fresh item.</summary>
        public readonly Entity Instance;
        /// <summary>The enhancement level.</summary>
        public readonly int Level;
        /// <summary>The player's lock.</summary>
        public readonly bool IsLocked;

        public SlotItem(ContentId id, int count, Entity instance, int level, bool isLocked)
        {
            Id = id;
            Count = count;
            Instance = instance;
            Level = level;
            IsLocked = isLocked;
        }

        public bool Equals(SlotItem other)
        {
            return Id == other.Id && Count == other.Count && Instance == other.Instance && Level == other.Level && IsLocked == other.IsLocked;
        }

        public override bool Equals(object? obj)
        {
            return obj is SlotItem other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Id, Count, Instance, Level, IsLocked);
        }
    }
}
