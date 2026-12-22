using System.Globalization;
using System.Text;
using Pit.Presentation;
using Pit.UI.Common;

namespace Pit.UI.Skills
{
    /// <summary>
    /// What learning a skill or raising it to its next level takes, the one place of its words ("character level", so it
    /// isn't read as the skill's level): as its tooltip says it after what it gives, on one line, "Needs: character level 9,
    /// 800 gold, Rare spellbook", the parts the character doesn't meet in <see cref="UiConfig.WarningColor"/> (for a body
    /// that reads markup: the book's name goes in as it is, RawText); the row's level need; and what is missing, for the
    /// button's tooltip. Called when a row is drawn or a tooltip shown, never each frame.
    /// </summary>
    public sealed class SkillNeedsText
    {
        private const string CharacterLevel = "character level ";
        // The same words starting a line.
        private const string CharacterLevelFirst = "Character level ";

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
            _text.Append(CharacterLevel).Append(row.Level.ToString(CultureInfo.InvariantCulture));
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

        /// <summary>"Character level 9": the row's level need, first on its needs line.</summary>
        public string LevelOf(in SkillRow row)
        {
            return CharacterLevelFirst + row.Level.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// "Missing: character level 2, 300 gold, Rare spellbook": what the row's learning or raising takes that the
        /// character lacks, for the button's tooltip (a name, written as it is); empty when nothing is missing.
        /// </summary>
        public string MissingOf(in SkillRow row)
        {
            _text.Clear();
            if (!row.HasLevel)
            {
                _text.Append(", ").Append(CharacterLevel).Append(row.Level.ToString(CultureInfo.InvariantCulture));
            }

            if (!row.HasGold)
            {
                _text.Append(", ").Append(row.Gold.ToString("N0", CultureInfo.InvariantCulture)).Append(" gold");
            }

            if (!row.HasBook)
            {
                _text.Append(", ").Append(_assets.ItemName(row.Book));
            }

            return _text.Length > 0 ? _text.Remove(0, 2).Insert(0, "Missing: ").ToString() : string.Empty;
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
