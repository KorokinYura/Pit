namespace Pit.UI.Common
{
    /// <summary>
    /// The colors of an item's texts by part (Yura, 2026-12-21), as markup made once from the UiConfig: the card's, the item
    /// tooltip's and the shop's and the forge's tooltip lines. Each part is written between its tag and <see cref="ColorTag.End"/>.
    /// </summary>
    public sealed class ItemMarkup
    {
        public ItemMarkup(UiConfig config)
        {
            var tag = default(ColorTag);
            Kind = tag.Of(config.ItemKindColor);
            Enhancement = tag.Of(config.EnhancementColor);
            Stat = tag.Of(config.LineColors.Gain);
            Description = tag.Of(config.DescriptionColor);
            Price = tag.Of(config.PriceColor);
            Hint = tag.Of(config.HintColor);
            Warning = tag.Of(config.WarningColor);
        }

        /// <summary>What the item is: its kind line ("One-handed sword · Rank 1"), the hover tooltip's type.</summary>
        public string Kind { get; }

        /// <summary>The +N before the name and the enhancement's part of a stat.</summary>
        public string Enhancement { get; }

        /// <summary>The stat lines; what using it gives has its lines' colors (<see cref="LineMarkup"/>).</summary>
        public string Stat { get; }

        public string Description { get; }

        /// <summary>A price: "Price 120", what it sells for, what buying it back costs, a list line's total.</summary>
        public string Price { get; }

        /// <summary>What a click does there.</summary>
        public string Hint { get; }

        /// <summary>"Locked", and why a place doesn't take it.</summary>
        public string Warning { get; }
    }
}
