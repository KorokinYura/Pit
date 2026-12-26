namespace Pit.UI.Common
{
    /// <summary>
    /// The colors of what a skill or an item gives by the kind of its lines (Yura, 2026-12-25 and 26), as markup made once from
    /// the UiConfig. Each line is written between its tag and <see cref="ColorTag.End"/>; what a skill needs keeps the text's color.
    /// </summary>
    public sealed class LineMarkup
    {
        public LineMarkup(UiConfig config)
        {
            var tag = default(ColorTag);
            var lines = config.LineColors;
            Level = tag.Of(lines.Level);
            Description = tag.Of(config.DescriptionColor);
            Gain = tag.Of(lines.Gain);
            Duration = tag.Of(lines.Duration);
            Use = tag.Of(lines.Use);
            Mana = tag.Of(lines.Mana);
            Cooldown = tag.Of(lines.Cooldown);
            Warning = tag.Of(config.WarningColor);
        }

        /// <summary>"Level 2".</summary>
        public string Level { get; }

        public string Description { get; }

        /// <summary>What it does.</summary>
        public string Gain { get; }

        /// <summary>How long its effect lasts.</summary>
        public string Duration { get; }

        /// <summary>How it is used: its reach, that it is aimed, that it stays on.</summary>
        public string Use { get; }

        /// <summary>What it costs or drains, and what a sleeping toggle waits for.</summary>
        public string Mana { get; }

        public string Cooldown { get; }

        /// <summary>A cost the character's mana is short of, a requirement its gear doesn't meet.</summary>
        public string Warning { get; }
    }
}
