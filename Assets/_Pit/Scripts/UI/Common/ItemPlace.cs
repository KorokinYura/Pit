namespace Pit.UI.Common
{
    /// <summary>Where a shown item is: it decides what its tooltip says can be done with it.</summary>
    public enum ItemPlace
    {
        /// <summary>Nothing is said: the bottom bar.</summary>
        Elsewhere = 0,
        /// <summary>A slot of an inventory window's bag.</summary>
        Inventory = 10,
        /// <summary>An equipment slot of an inventory window.</summary>
        Equipment = 20,
        /// <summary>A slot of the stash window.</summary>
        Stash = 30,
        /// <summary>A shop's good on the Buy tab's left grid: a right click lists one, Shift+right click a stack.</summary>
        ShopGood = 40,
        /// <summary>A sale on the Buyback tab's left grid: a right click lists it whole.</summary>
        ShopSale = 41,
        /// <summary>A line of a Buy or Sell list: a right click takes one back, Shift+right click the line.</summary>
        ShopLine = 42,
        /// <summary>A sale's line of the Buyback list: a right click takes it back.</summary>
        ShopSaleLine = 43,
        /// <summary>A stash item the shop doesn't take (locked or unsellable): a right click lists nothing.</summary>
        ShopDimmed = 44,
        /// <summary>A stash item on the Sell tab's left grid: a right click lists one, Shift+right click all that is left of it.</summary>
        ShopStashItem = 45,
    }
}
