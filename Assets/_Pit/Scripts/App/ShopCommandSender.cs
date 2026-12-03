using Pit.Sim.Content;
using Pit.Sim.Economy;
using Pit.Sim.Items;

namespace Pit.App
{
    public sealed class ShopCommandSender : IShopCommandSender
    {
        private readonly SimRequestWriter _writer;

        public ShopCommandSender(SimRequestWriter writer)
        {
            _writer = writer;
        }

        public void Buy(ContentId shopId, ContentId itemId, int count, ItemContainerRef target)
        {
            _writer.Write(new BuyItemRequest { ShopId = shopId, ItemId = itemId, Count = count, Target = target });
        }

        public void Sell(int stashSlot, ContentId itemId, int count)
        {
            _writer.Write(new SellItemRequest { Slot = stashSlot, ItemId = itemId, Count = count });
        }

        public void Buyback(int index, ContentId itemId)
        {
            _writer.Write(new BuybackItemRequest { Index = index, ItemId = itemId });
        }
    }
}
