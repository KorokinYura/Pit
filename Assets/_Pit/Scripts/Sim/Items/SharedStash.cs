using Unity.Entities;

namespace Pit.Sim.Items
{
    /// <summary>The shared stash singleton; its InventorySlot buffer grows up to a number of filled slots and is always in the hub.</summary>
    public struct SharedStash : IComponentData
    {
        /// <summary>
        /// How many filled slots it holds (SimConfig.StashCapacity). It limits what is added, not what is there: a save with
        /// more loads whole (InventoryEditor).
        /// </summary>
        public int Capacity;
    }
}
