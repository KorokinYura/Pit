using System.Text;
using Pit.Sim.Content;
using Pit.UI.Common;

namespace Pit.UI.Forge
{
    /// <summary>
    /// The Dismantle tab's tooltip lines under an item's stats (decision 42): what it is, the crystals one gives, and what a
    /// right click does with it there; a locked item says why it can't be listed. In the card's colors (<see cref="ItemMarkup"/>:
    /// the kind line, the hints, why it can't be listed). Written into the tooltip's builder with no new string.
    /// </summary>
    public sealed class DismantleTips
    {
        private readonly ItemText _text;

        public DismantleTips(ItemText text)
        {
            _text = text;
        }

        /// <summary>A stash item on the grid that can be listed.</summary>
        public void Item(StringBuilder text, ContentId item, int crystals)
        {
            AddLine(Crystals(text, item, crystals), _text.Markup.Hint, ListTexts.ToList);
        }

        /// <summary>A stash item on the grid that can't be listed now: why.</summary>
        public void Dimmed(StringBuilder text, ContentId item, string reason)
        {
            AddLine(text.Append(_text.KindLineOf(item)), _text.Markup.Warning, reason);
        }

        /// <summary>A line of the list.</summary>
        public void Line(StringBuilder text, ContentId item, int crystals)
        {
            AddLine(Crystals(text, item, crystals), _text.Markup.Hint, ListTexts.Back);
        }

        private StringBuilder Crystals(StringBuilder text, ContentId item, int crystals)
        {
            text.Append(_text.KindLineOf(item)).Append("\nCrystals: ");
            return default(NumberText).AppendGrouped(text, crystals);
        }

        /// <summary>A new line in a color.</summary>
        private void AddLine(StringBuilder text, string color, string line)
        {
            text.Append('\n').Append(color).Append(line).Append(ColorTag.End);
        }
    }
}
