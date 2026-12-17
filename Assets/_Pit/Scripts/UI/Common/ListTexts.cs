using Pit.Sim.Economy;

namespace Pit.UI.Common
{
    /// <summary>
    /// What a window with a pick list says of its left grid and its list (the shop's tabs, the forge's Dismantle tab; the
    /// forge's recipe list says the empty texts too): in the grid while it shows nothing, on the window's line, in the
    /// confirm button's tooltip.
    /// </summary>
    public sealed class ListTexts
    {
        public const string Listed = "Everything is in the list.";
        public const string NoneInCategory = "Nothing in this category.";
        public const string NothingFound = "Nothing found.";
        public const string Empty = ShopRefusals.Empty;
        public const string Full = "The list is full.";
        public const string Dropped = "A listed item changed; it left the list.";
        public const string ToList = "Right click: to the list";
        public const string Back = "Right click: back";
    }
}
