using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Items
{
    public enum EnhanceOutcome
    {
        Succeeded = 0,
        /// <summary>A stable scroll failed: the item and its level are untouched.</summary>
        Failed = 10,
        /// <summary>A normal scroll failed: the item is gone and its crystals are in the stash.</summary>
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
        /// <summary>Crystals that reached the stash from a destroyed item; 0 otherwise.</summary>
        public int CrystalCount;
    }

    /// <summary>An item broken into crystals (+ SimEvent).</summary>
    public struct ItemDismantledEvent : IComponentData
    {
        public ContentId ItemId;
        public ContentId CrystalItemId;
        public int CrystalCount;
    }
}
