using System.Collections.Generic;
using System.Linq;
using Pit.Commands;
using Pit.Sim.Content;
using Pit.Sim.Economy;
using Pit.Sim.Items;

namespace Pit.Tests.Support
{
    /// <summary>
    /// An <see cref="IShopCommandSender"/> that only writes down the deals it was asked to send, in order, each with a
    /// copy of its lines, and numbers them from 1 as the real sender does.
    /// </summary>
    public sealed class RecordingShopSender : IShopCommandSender
    {
        private ulong _lastDealId;

        public List<(ulong DealId, ContentId ShopId, ItemContainerRef Target, BuyRequestLine[] Lines)> Buys { get; } = new List<(ulong DealId, ContentId ShopId, ItemContainerRef Target, BuyRequestLine[] Lines)>();

        public List<(ulong DealId, SellRequestLine[] Lines)> Sells { get; } = new List<(ulong DealId, SellRequestLine[] Lines)>();

        public List<(ulong DealId, BuybackRequestLine[] Lines)> Buybacks { get; } = new List<(ulong DealId, BuybackRequestLine[] Lines)>();

        public ulong Buy(ContentId shopId, ItemContainerRef target, IReadOnlyList<BuyRequestLine> lines)
        {
            Buys.Add((++_lastDealId, shopId, target, lines.ToArray()));
            return _lastDealId;
        }

        public ulong Sell(IReadOnlyList<SellRequestLine> lines)
        {
            Sells.Add((++_lastDealId, lines.ToArray()));
            return _lastDealId;
        }

        public ulong Buyback(IReadOnlyList<BuybackRequestLine> lines)
        {
            Buybacks.Add((++_lastDealId, lines.ToArray()));
            return _lastDealId;
        }
    }
}
