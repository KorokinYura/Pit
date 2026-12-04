using Pit.Sim.Content;
using Pit.Sim.Items;

namespace Pit.Commands
{
    /// <summary>Shop commands; invalid ones come back as CommandRejectedEvents.</summary>
    public interface IShopCommandSender
    {
        /// <summary>Buys from a shop into the stash or a character's inventory in the hub.</summary>
        void Buy(ContentId shopId, ContentId itemId, int count, ItemContainerRef target);

        /// <summary>Sells from a stash slot; <paramref name="count"/> 0 sells the whole stack.</summary>
        void Sell(int stashSlot, ContentId itemId, int count);

        /// <summary>Buys back the recent sale with this BuybackEntry.SaleId.</summary>
        void Buyback(ulong saleId);
    }
}
