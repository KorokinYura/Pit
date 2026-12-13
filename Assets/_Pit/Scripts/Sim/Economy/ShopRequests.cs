using Pit.Sim.Content;
using Pit.Sim.Items;
using Unity.Entities;

namespace Pit.Sim.Economy
{
    // A confirmed shop list is one deal: one request entity with a buffer of its lines, handled whole (all lines or none)
    // and destroyed by the system that handles it. DealId is the sender's number for it, the key of its kind's
    // ShopDealAnswer.

    /// <summary>Buys the BuyRequestLine buffer's goods from a shop into an inventory in the hub (a character's or the stash).</summary>
    public struct BuyRequest : IComponentData
    {
        public ulong DealId;
        public ContentId ShopId;
        public ItemContainerRef Target;
    }

    /// <summary>One good of a buy deal; its count may be more than a stack (it fills slots as a buy of that count does).</summary>
    [InternalBufferCapacity(0)]
    public struct BuyRequestLine : IBufferElementData
    {
        public ContentId ItemId;
        public int Count;
    }

    /// <summary>Sells the SellRequestLine buffer's stash slots, the only place items are sold from.</summary>
    public struct SellRequest : IComponentData
    {
        public ulong DealId;
    }

    /// <summary>
    /// One stash slot of a sell deal. ItemId and Instance are what the player listed there (Instance is Entity.Null for a
    /// fresh item): the slot may change before the tick, and a sale can't be undone. Count is how many, at least 1.
    /// </summary>
    [InternalBufferCapacity(0)]
    public struct SellRequestLine : IBufferElementData
    {
        public int Slot;
        public ContentId ItemId;
        public Entity Instance;
        public int Count;
    }

    /// <summary>Buys back the BuybackRequestLine buffer's recent sales into the stash.</summary>
    public struct BuybackRequest : IComponentData
    {
        public ulong DealId;
    }

    /// <summary>One recent sale of a buyback deal, by its BuybackEntry.SaleId.</summary>
    [InternalBufferCapacity(0)]
    public struct BuybackRequestLine : IBufferElementData
    {
        public ulong SaleId;
    }
}
