using Pit.Sim.Content;
using Pit.Sim.Items;
using Unity.Entities;

namespace Pit.Sim.Economy
{
    // Each request lives on its own entity and is destroyed by the system that handles it.

    /// <summary>Buys items from a shop into an inventory in the hub (a character's or the stash).</summary>
    public struct BuyItemRequest : IComponentData
    {
        public ContentId ShopId;
        public ContentId ItemId;
        public int Count;
        public ItemContainerRef Target;
    }

    /// <summary>Sells items from a slot of a container in the hub; Count 0 sells the whole stack.</summary>
    public struct SellItemRequest : IComponentData
    {
        public ItemContainerRef Source;
        public int Slot;
        public int Count;
    }
}
