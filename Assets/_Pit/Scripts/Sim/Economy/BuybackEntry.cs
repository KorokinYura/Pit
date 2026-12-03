using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Economy
{
    /// <summary>Tag of the buyback list singleton; its BuybackEntry buffer holds the last sales, oldest first.</summary>
    public struct BuybackList : IComponentData
    {
    }

    /// <summary>
    /// One recent sale that can be bought back for the gold it paid. Instance keeps a sold upgraded item alive (with its
    /// upgrades) until a newer sale pushes the entry out of the list.
    /// </summary>
    [InternalBufferCapacity(0)]
    public struct BuybackEntry : IBufferElementData
    {
        public ContentId ItemId;
        public int Count;
        public Entity Instance;
        public long Price;
    }
}
