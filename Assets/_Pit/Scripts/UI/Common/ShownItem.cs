using System;
using Pit.Presentation.Items;
using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.UI.Common
{
    /// <summary>An item in a slot as the player sees it. The default value is an empty slot.</summary>
    public readonly struct ShownItem : IEquatable<ShownItem>
    {
        public readonly ContentId Id;
        /// <summary>The upgraded item's instance; <see cref="Entity.Null"/> for a stack or a fresh item.</summary>
        public readonly Entity Instance;
        /// <summary>The enhancement level.</summary>
        public readonly int Level;
        /// <summary>The player's lock on its slot.</summary>
        public readonly bool IsLocked;
        public readonly ItemPlace Place;
        /// <summary>
        /// The set pieces its owner wears, which its card and tooltip count; the default (read from no one) for an item of no
        /// one's (a stash's, a shop's), which counts the selected character's (<see cref="SelectedSets"/>).
        /// </summary>
        public readonly WornSets Sets;

        public ShownItem(ContentId id, Entity instance = default, int level = 0, bool isLocked = false, ItemPlace place = ItemPlace.Elsewhere, in WornSets sets = default)
        {
            Id = id;
            Instance = instance;
            Level = level;
            IsLocked = isLocked;
            Place = place;
            Sets = sets;
        }

        public bool IsNone => Id.IsNone;

        /// <summary>Whether the slot still holds the item that was shown, however changed.</summary>
        public bool IsSameItemAs(in ShownItem other)
        {
            return Id == other.Id && Instance == other.Instance;
        }

        public bool Equals(ShownItem other)
        {
            return IsSameItemAs(other) && Level == other.Level && IsLocked == other.IsLocked && Place == other.Place && Sets.Equals(other.Sets);
        }

        public override bool Equals(object? obj)
        {
            return obj is ShownItem other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Id, Instance, Level, IsLocked, Place, Sets);
        }
    }
}
