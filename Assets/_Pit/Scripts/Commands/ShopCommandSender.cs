using System.Collections.Generic;
using Pit.Sim.Content;
using Pit.Sim.Economy;
using Pit.Sim.Items;

namespace Pit.Commands
{
    /// <summary>Writes each deal as one request entity with its lines, numbered from its own counter (never reused while the game runs).</summary>
    public sealed class ShopCommandSender : IShopCommandSender
    {
        private readonly SimRequestWriter _writer;
        private ulong _lastDealId;

        public ShopCommandSender(SimRequestWriter writer)
        {
            _writer = writer;
        }

        public ulong Buy(ContentId shopId, ItemContainerRef target, IReadOnlyList<BuyRequestLine> lines)
        {
            _writer.Write(new BuyRequest { DealId = ++_lastDealId, ShopId = shopId, Target = target }, lines);
            return _lastDealId;
        }

        public ulong Sell(IReadOnlyList<SellRequestLine> lines)
        {
            _writer.Write(new SellRequest { DealId = ++_lastDealId }, lines);
            return _lastDealId;
        }

        public ulong Buyback(IReadOnlyList<BuybackRequestLine> lines)
        {
            _writer.Write(new BuybackRequest { DealId = ++_lastDealId }, lines);
            return _lastDealId;
        }
    }
}
