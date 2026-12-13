using System.Collections.Generic;
using Pit.Commands;
using Pit.Sim.Content;
using Pit.Sim.Items;

namespace Pit.Tests.Support
{
    /// <summary>An <see cref="IShopCommandSender"/> that only writes down what it was asked to send, in order.</summary>
    public sealed class RecordingShopSender : IShopCommandSender
    {
        public List<(ContentId ShopId, ContentId ItemId, int Count, ItemContainerRef Target)> Buys { get; } = new List<(ContentId ShopId, ContentId ItemId, int Count, ItemContainerRef Target)>();

        public List<(int Slot, ContentId ItemId, int Count)> Sells { get; } = new List<(int Slot, ContentId ItemId, int Count)>();

        public List<ulong> Buybacks { get; } = new List<ulong>();

        public void Buy(ContentId shopId, ContentId itemId, int count, ItemContainerRef target)
        {
            Buys.Add((shopId, itemId, count, target));
        }

        public void Sell(int stashSlot, ContentId itemId, int count)
        {
            Sells.Add((stashSlot, itemId, count));
        }

        public void Buyback(ulong saleId)
        {
            Buybacks.Add(saleId);
        }
    }
}
