using System.Text;
using Pit.Sim.Content;
using Pit.UI.Common;

namespace Pit.UI.Shop
{
    /// <summary>
    /// The shop's tooltip lines under an item's stats (decision 18): what it is, its price, and what a right click does with
    /// it there, counts included; in the card's colors (<see cref="ItemMarkup"/>: the kind line, the price, the hints, why
    /// the shop doesn't take it). Written into the tooltip's builder with no new string.
    /// </summary>
    public sealed class ShopTips
    {
        private readonly ItemText _text;

        public ShopTips(ItemText text)
        {
            _text = text;
        }

        private ItemMarkup Markup => _text.Markup;

        /// <summary>A good on the Buy tab: the price of one; a stack's size when it stacks.</summary>
        public void Good(StringBuilder text, ContentId item, long price, int stack)
        {
            Kind(text, item);
            Price(text, "Price ", price);
            Hint(text, ShopHints.OneToList);
            if (stack > 1)
            {
                Number(NewLine(text, Markup.Hint).Append(ShopHints.WholeStack).Append(" ("), stack).Append(')').Append(ColorTag.End);
            }
        }

        /// <summary>A stash item on the Sell tab: what one sells for; what is left of its stack when more than one.</summary>
        public void Sold(StringBuilder text, ContentId item, long price, int left)
        {
            Kind(text, item);
            Price(text, "Sells for ", price);
            Hint(text, ShopHints.OneToList);
            if (left > 1)
            {
                Number(NewLine(text, Markup.Hint).Append(ShopHints.AllOfIt).Append(" ("), left).Append(')').Append(ColorTag.End);
            }
        }

        /// <summary>A stash item the shop doesn't take: why.</summary>
        public void Dimmed(StringBuilder text, ContentId item, string reason)
        {
            Kind(text, item);
            NewLine(text, Markup.Warning).Append(reason).Append(ColorTag.End);
        }

        /// <summary>A sale on the Buyback tab: what buying it back costs.</summary>
        public void Sale(StringBuilder text, ContentId item, long price)
        {
            Kind(text, item);
            Price(text, "Buy back for ", price);
            Hint(text, ShopHints.SaleToList);
        }

        /// <summary>A Buy or Sell list's line: its count and the line's price.</summary>
        public void Line(StringBuilder text, ContentId item, int count, long price)
        {
            Kind(text, item);
            Number(Number(NewLine(text, Markup.Price), count).Append(" for "), price).Append(ColorTag.End);
            Hint(text, ShopHints.OneBack);
            if (count > 1)
            {
                Hint(text, ShopHints.WholeLine);
            }
        }

        /// <summary>A Buyback list's line: a whole sale, taken back whole.</summary>
        public void SaleLine(StringBuilder text, ContentId item, int count, long price)
        {
            Kind(text, item);
            Number(Number(NewLine(text, Markup.Price), count).Append(" for "), price).Append(ColorTag.End);
            Hint(text, ShopHints.SaleBack);
        }

        private void Kind(StringBuilder text, ContentId item)
        {
            text.Append(_text.KindLineOf(item));
        }

        private void Price(StringBuilder text, string words, long price)
        {
            Number(NewLine(text, Markup.Price).Append(words), price).Append(ColorTag.End);
        }

        private void Hint(StringBuilder text, string hint)
        {
            NewLine(text, Markup.Hint).Append(hint).Append(ColorTag.End);
        }

        /// <summary>A new line, opened in a color.</summary>
        private StringBuilder NewLine(StringBuilder text, string color)
        {
            return text.Append('\n').Append(color);
        }

        private StringBuilder Number(StringBuilder text, long value)
        {
            return default(NumberText).AppendGrouped(text, value);
        }
    }
}
