using System.Text;
using Pit.Sim.Content;
using Pit.UI.Common;

namespace Pit.UI.Shop
{
    /// <summary>
    /// The shop's tooltip lines under an item's stats (decision 18): what it is, its price, and what a right click does with
    /// it there, counts included. Written into the tooltip's builder with no new string.
    /// </summary>
    public sealed class ShopTips
    {
        private readonly ItemText _text;

        public ShopTips(ItemText text)
        {
            _text = text;
        }

        /// <summary>A good on the Buy tab: the price of one; a stack's size when it stacks.</summary>
        public void Good(StringBuilder text, ContentId item, long price, int stack)
        {
            Kind(text, item);
            Number(text.Append("\nPrice "), price);
            text.Append('\n').Append(ShopHints.OneToList);
            if (stack > 1)
            {
                Number(text.Append('\n').Append(ShopHints.WholeStack).Append(" ("), stack).Append(')');
            }
        }

        /// <summary>A stash item on the Sell tab: what one sells for; what is left of its stack when more than one.</summary>
        public void Sold(StringBuilder text, ContentId item, long price, int left)
        {
            Kind(text, item);
            Number(text.Append("\nSells for "), price);
            text.Append('\n').Append(ShopHints.OneToList);
            if (left > 1)
            {
                Number(text.Append('\n').Append(ShopHints.AllOfIt).Append(" ("), left).Append(')');
            }
        }

        /// <summary>A stash item the shop doesn't take: why.</summary>
        public void Dimmed(StringBuilder text, ContentId item, string reason)
        {
            Kind(text, item);
            text.Append('\n').Append(reason);
        }

        /// <summary>A sale on the Buyback tab: what buying it back costs.</summary>
        public void Sale(StringBuilder text, ContentId item, long price)
        {
            Kind(text, item);
            Number(text.Append("\nBuy back for "), price);
            text.Append('\n').Append(ShopHints.SaleToList);
        }

        /// <summary>A Buy or Sell list's line: its count and the line's price.</summary>
        public void Line(StringBuilder text, ContentId item, int count, long price)
        {
            Kind(text, item);
            Number(Number(text.Append('\n'), count).Append(" for "), price);
            text.Append('\n').Append(ShopHints.OneBack);
            if (count > 1)
            {
                text.Append('\n').Append(ShopHints.WholeLine);
            }
        }

        /// <summary>A Buyback list's line: a whole sale, taken back whole.</summary>
        public void SaleLine(StringBuilder text, ContentId item, int count, long price)
        {
            Kind(text, item);
            Number(Number(text.Append('\n'), count).Append(" for "), price);
            text.Append('\n').Append(ShopHints.SaleBack);
        }

        private void Kind(StringBuilder text, ContentId item)
        {
            text.Append(_text.KindLineOf(item));
        }

        private StringBuilder Number(StringBuilder text, long value)
        {
            return default(NumberText).AppendGrouped(text, value);
        }
    }
}
