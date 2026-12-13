using System.Collections.Generic;
using Pit.Sim.Content;
using Pit.Sim.Economy;
using Pit.Sim.Items;

namespace Pit.Commands
{
    /// <summary>
    /// Shop deals: each call sends one whole list as one deal, all its lines or none, and returns the deal's id, the key of
    /// its kind's ShopDealAnswer. The lines are copied during the call, so the caller may reuse its list at once. A refused
    /// deal also comes back as a CommandRejectedEvent.
    /// </summary>
    public interface IShopCommandSender
    {
        /// <summary>Buys the lines' goods from a shop into the stash or a character's inventory in the hub.</summary>
        ulong Buy(ContentId shopId, ItemContainerRef target, IReadOnlyList<BuyRequestLine> lines);

        /// <summary>Sells the lines' counts from their stash slots.</summary>
        ulong Sell(IReadOnlyList<SellRequestLine> lines);

        /// <summary>Buys back the lines' recent sales into the stash.</summary>
        ulong Buyback(IReadOnlyList<BuybackRequestLine> lines);
    }
}
