using Pit.Sim.Content;

namespace Pit.UI.Common
{
    /// <summary>
    /// The colors of an item's texts by part (Yura, 2026-12-21), as markup made once from the UiConfig: the card's, the item
    /// tooltip's and the shop's and the forge's tooltip lines. Each part is written between its tag and <see cref="ColorTag.End"/>.
    /// </summary>
    public sealed class ItemMarkup
    {
        private readonly UiConfig _config;
        private readonly string[] _rarities;

        public ItemMarkup(UiConfig config)
        {
            _config = config;
            var tag = default(ColorTag);
            Kind = tag.Of(config.ItemKindColor);
            Enhancement = tag.Of(config.EnhancementColor);
            Stat = tag.Of(config.ItemStatColor);
            Description = tag.Of(config.DescriptionColor);
            Price = tag.Of(config.PriceColor);
            Hint = tag.Of(config.HintColor);
            Warning = tag.Of(config.WarningColor);
            _rarities = new string[config.RarityNameColors.Length];
            for (int i = 0; i < _rarities.Length; i++)
            {
                _rarities[i] = tag.Of(config.RarityNameColors[i]);
            }
        }

        /// <summary>What the item is: its kind line ("One-handed weapon · Rank 1 · "), its type.</summary>
        public string Kind { get; }

        /// <summary>The +N, the enhancement's part of a stat, the "Enhancement 3 / 10" line.</summary>
        public string Enhancement { get; }

        /// <summary>The stat lines and what using it gives.</summary>
        public string Stat { get; }

        public string Description { get; }

        /// <summary>A price: "Price 120", what it sells for, what buying it back costs, a list line's total.</summary>
        public string Price { get; }

        /// <summary>What a click does there.</summary>
        public string Hint { get; }

        /// <summary>"Locked", and why a place doesn't take it.</summary>
        public string Warning { get; }

        /// <summary>A rarity's word, in the rarity's name color.</summary>
        public string RarityOf(ItemRarity rarity)
        {
            return _rarities[_config.IndexOf(rarity)];
        }
    }
}
