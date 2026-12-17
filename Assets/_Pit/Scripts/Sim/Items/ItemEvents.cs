using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Items
{
    public enum EnhanceOutcome
    {
        Succeeded = 0,
        /// <summary>A stable scroll failed: the item and its level are untouched.</summary>
        Failed = 10,
        /// <summary>A normal scroll failed: the item is gone; its crystals are in its character's bag, what didn't fit and a stash item's in the stash.</summary>
        Destroyed = 20,
    }

    /// <summary>One enhancement attempt (+ SimEvent). Level is the new level after a success, otherwise the level the item had.</summary>
    public struct ItemEnhancedEvent : IComponentData
    {
        public ItemContainerRef Container;
        public int Slot;
        public ContentId ItemId;
        public int Level;
        public EnhanceOutcome Outcome;
        /// <summary>Crystals of a destroyed item that went into its character's bag; 0 otherwise.</summary>
        public int BagCrystalCount;
        /// <summary>Crystals of a destroyed item that went into the stash; 0 otherwise.</summary>
        public int StashCrystalCount;
    }

    /// <summary>An item broken into crystals, one per line of a dismantle deal (+ SimEvent).</summary>
    public struct ItemDismantledEvent : IComponentData
    {
        public ContentId ItemId;
        public ContentId CrystalItemId;
        public int CrystalCount;
    }
}
