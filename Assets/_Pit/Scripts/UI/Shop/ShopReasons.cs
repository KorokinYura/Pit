using Pit.UI.Common;

namespace Pit.UI.Shop
{
    /// <summary>The shop window's own reasons: on its line, in a confirm button's tooltip, in a dimmed item's lines.</summary>
    public sealed class ShopReasons
    {
        public const string NotBought = ShopHints.NotBought;
        public const string Locked = "Locked.";
        public const string Full = "The list is full.";
        public const string Empty = "The list is empty.";
        public const string NoGold = "Not enough gold.";
        public const string Waiting = "Waiting for the shop's answer.";
        public const string Dropped = "A listed item changed; it left the list.";
        public const string Listed = "Everything is in the list.";
    }
}
