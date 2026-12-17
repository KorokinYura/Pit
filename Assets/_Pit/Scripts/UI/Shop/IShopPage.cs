using Pit.Sim.Economy;
using Pit.Sim.Items;
using Pit.UI.Common;

namespace Pit.UI.Shop
{
    /// <summary>
    /// One tab of the shop window with its own list (decision 14): what its left grid shows, what a right click lists or
    /// takes back, its list's total, and its one deal, sent on the confirm and waited for until its answer (decision 15).
    /// </summary>
    public interface IShopPage
    {
        PickList List { get; }

        /// <summary>The sum of the lines' prices (decision 16).</summary>
        long Total { get; }

        /// <summary>Its deal was sent and its answer not read yet: the list is frozen.</summary>
        bool IsWaiting { get; }

        /// <summary>Lines listed and none waiting.</summary>
        bool MayReset { get; }

        /// <summary>What the confirm button says: Buy, Sell or Buy back.</summary>
        string ConfirmLabel { get; }

        /// <summary>The left grid's tooltip lines.</summary>
        IItemTipLines GoodsTips { get; }

        /// <summary>The list's tooltip lines.</summary>
        IItemTipLines ListTips { get; }

        /// <summary>
        /// While shown, every frame: the tab's reads, then, unless it waits, its lines checked against them (decision 18).
        /// Returns whether lines dropped out.
        /// </summary>
        bool Read();

        /// <summary>Its left grid and its list, what changed since the last draw (a tab shown anew rewinds both grids, so everything).</summary>
        void Draw();

        /// <summary>A right click on the left grid's view: one unit to the list, or a whole stack; returns why nothing was listed, "" for none said.</summary>
        string Pick(int view, bool isWhole);

        /// <summary>A right click on a list's line: one unit back, or the whole line.</summary>
        void Return(int line, bool isWhole);

        /// <summary>Why the confirm button is off; "" while it can be confirmed.</summary>
        string WhyNotConfirm(long gold);

        /// <summary>Sends the list as one deal and waits for its answer; a buy goes into the target, the others from and to the stash.</summary>
        void Confirm(ItemContainerRef target);

        /// <summary>
        /// Every frame, shown or not: when the answer names the deal it waits for, the wait ends; done clears the list and
        /// returns "", refused keeps it and returns the reason. Any other answer returns "".
        /// </summary>
        string Settle(in ShopDealAnswer answer);

        /// <summary>Whether its left grid has the category filter and the search field (Buy and Sell, decisions 20 and 24).</summary>
        bool HasFilter { get; }

        /// <summary>The category its left grid shows; All at each opening.</summary>
        ItemCategory Category { get; }

        /// <summary>The text its left grid's names must contain, case ignored; empty at each opening.</summary>
        string Search { get; }

        /// <summary>Shows only a category in its left grid (decision 21); its list untouched. Nothing without a filter or for the same category.</summary>
        void Filter(ItemCategory category);

        /// <summary>Searches its left grid by name (decision 24); its list untouched. Nothing without a filter or for the same text.</summary>
        void Find(string text);

        /// <summary>The window closed: the list empty, no wait.</summary>
        void Forget();
    }
}
