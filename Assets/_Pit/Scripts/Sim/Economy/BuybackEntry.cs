using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Economy
{
    /// <summary>
    /// The buyback list singleton; its BuybackEntry buffer holds the last sales, oldest first. LastSaleId is the id of the
    /// newest sale; ids only name entries within a session, so a load numbers the restored entries from 1 again.
    /// </summary>
    public struct BuybackList : IComponentData
    {
        public ulong LastSaleId;
    }

    /// <summary>
    /// One recent sale that can be bought back for the gold it paid. Instance keeps a sold upgraded item alive (with its
    /// upgrades) until a newer sale pushes the entry out of the list. SaleId names the entry in a buyback request, so
    /// sales and buybacks that shift the list in the same tick never make a request land on another entry.
    /// </summary>
    [InternalBufferCapacity(0)]
    public struct BuybackEntry : IBufferElementData
    {
        public ulong SaleId;
        public ContentId ItemId;
        public int Count;
        public Entity Instance;
        public long Price;
    }
}
