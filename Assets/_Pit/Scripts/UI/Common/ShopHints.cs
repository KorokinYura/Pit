namespace Pit.UI.Common
{
    /// <summary>
    /// What a right click does with an item in the shop window, and why the shop doesn't take one (decision 18): one set of
    /// words for the item card's hints and the shop's tooltip lines, which add the counts.
    /// </summary>
    public sealed class ShopHints
    {
        public const string OneToList = "Right click: one to the list";
        public const string WholeStack = "Shift+right click: a whole stack";
        public const string AllOfIt = "Shift+right click: all of it";
        public const string SaleToList = "Right click: to the list";
        public const string OneBack = "Right click: one back";
        public const string WholeLine = "Shift+right click: the whole line";
        public const string SaleBack = "Right click: back";
        public const string NotBought = "The shop doesn't buy this.";
    }
}
