using System.Globalization;
using System.Text;
using Pit.Presentation;
using Pit.UI.Common;

namespace Pit.UI.Skills
{
    /// <summary>
    /// What learning a skill or raising it to its next level takes, as its tooltip says it after what it gives, on one line:
    /// "Needs: character level 9, 800 gold, Rare spellbook", the parts the character doesn't meet in
    /// <see cref="UiConfig.WarningColor"/>. For a body that reads markup: the book's name goes in as it is (RawText).
    /// Called when a row is drawn or a tooltip shown, never each frame.
    /// </summary>
    public sealed class SkillNeedsText
    {
        private readonly ContentAssetIndex _assets;
        private readonly string _warning;
        private readonly StringBuilder _text = new StringBuilder();

        public SkillNeedsText(ContentAssetIndex assets, UiConfig config)
        {
            _assets = assets;
            _warning = default(ColorTag).Of(config.WarningColor);
        }

        /// <summary>Empty for a row that takes nothing to learn or raise (a skill at its maximum level).</summary>
        public string Of(in SkillRow row)
        {
            if (!row.IsLearnable && !row.IsRaisable)
            {
                return string.Empty;
            }

            _text.Clear();
            _text.Append("Needs: ");
            Open(row.HasLevel);
            _text.Append("character level ").Append(row.Level.ToString(CultureInfo.InvariantCulture));
            Close(row.HasLevel);
            if (row.Gold > 0)
            {
                _text.Append(", ");
                Open(row.HasGold);
                _text.Append(row.Gold.ToString("N0", CultureInfo.InvariantCulture)).Append(" gold");
                Close(row.HasGold);
            }

            if (!row.Book.IsNone)
            {
                _text.Append(", ");
                Open(row.HasBook);
                default(RawText).Append(_text, _assets.ItemName(row.Book));
                Close(row.HasBook);
            }

            return _text.ToString();
        }

        /// <summary>"1", or "1, stash 2" while the stash is in reach: the row's count after the book's name.</summary>
        public string CountOf(in SkillRow row)
        {
            return row.StashCount == SkillRow.NoStash ? $"{row.BookCount}" : $"{row.BookCount}, stash {row.StashCount}";
        }

        private void Open(bool isMet)
        {
            if (!isMet)
            {
                _text.Append(_warning);
            }
        }

        private void Close(bool isMet)
        {
            if (!isMet)
            {
                _text.Append(ColorTag.End);
            }
        }
    }
}
