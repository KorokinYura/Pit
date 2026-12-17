using Pit.Sim.Economy;
using Pit.UI.Common;

namespace Pit.UI.Shop
{
    /// <summary>
    /// The shop window's own reasons: on its line, in a confirm button's tooltip, in a dimmed item's lines. What every
    /// window with a pick list says is in <see cref="ListTexts"/>.
    /// </summary>
    public sealed class ShopReasons
    {
        public const string NotBought = ShopHints.NotBought;
        public const string Locked = "Locked.";
        public const string NoGold = ShopRefusals.NoGold;
        public const string Waiting = "Waiting for the shop's answer.";
    }
}
