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

    /// <summary>
    /// Sells items from a slot of the shared stash, the only place items are sold from; Count 0 sells the whole stack.
    /// ItemId is the item the player saw there: earlier commands in the tick may refill the slot, and a sale can't be undone.
    /// </summary>
    public struct SellItemRequest : IComponentData
    {
        public int Slot;
        public ContentId ItemId;
        public int Count;
    }

    /// <summary>
    /// Buys back the recent sale at Index of the buyback list into the stash. ItemId is the item the player saw there:
    /// sales and buybacks earlier in the tick may have shifted the list, and a shifted entry of another item is rejected.
    /// </summary>
    public struct BuybackItemRequest : IComponentData
    {
        public int Index;
        public ContentId ItemId;
    }
}
