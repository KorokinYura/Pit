using Unity.Entities;

namespace Pit.Sim.Items
{
    /// <summary>The shared stash singleton; its InventorySlot buffer grows up to a number of filled slots and is always in the hub.</summary>
    public struct SharedStash : IComponentData
    {
        /// <summary>
        /// How many filled slots it holds (SimConfig.StashCapacity). Only two things take it over: a save with more loads
        /// whole, and the crystals of an item broken by enhancing always go in (ItemContainers.GetUncappedInventory). No
        /// other operation makes a stash at or over it grow (InventoryEditor).
        /// </summary>
        public int Capacity;
    }
}
