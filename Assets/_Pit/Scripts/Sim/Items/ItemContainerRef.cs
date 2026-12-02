using System;
using Unity.Entities;

namespace Pit.Sim.Items
{
    /// <summary>Addresses one item container: an owner entity and which of its buffers.</summary>
    public struct ItemContainerRef : IEquatable<ItemContainerRef>
    {
        public Entity Owner;
        public ContainerKind Kind;

        public bool Equals(ItemContainerRef other)
        {
            return Owner == other.Owner && Kind == other.Kind;
        }

        public override bool Equals(object obj)
        {
            return obj is ItemContainerRef other && Equals(other);
        }

        public override int GetHashCode()
        {
            return Owner.GetHashCode() * 31 + (int)Kind;
        }
    }
}
