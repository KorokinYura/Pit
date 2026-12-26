using System.Text;
using Pit.Presentation;
using Pit.Sim.Content;
using Pit.Sim.Skills;
using UnityEngine;

namespace Pit.UI.Common
{
    /// <summary>
    /// The tooltip of a skill on one level, wherever it is, its lines colored by kind (<see cref="LineMarkup"/>): the level
    /// ("Level 2"), what the level gives (from the content; what a use costs in the warning color while the character's mana is
    /// short), when it wakes (a toggle asleep for mana, on the bar), the description, in an item card's order (Yura,
    /// 2026-12-26), what it needs (the lines the shown character's gear doesn't meet in the warning color; Yura, 2026-12-21)
    /// and what the caller adds. The bar and the known
    /// skills' tabs show the level the character has, the Learn tab the one it would reach (Yura, 2026-12-25). A shot's range
    /// is the shown character's, and a skill's hits, area and name (<see cref="SkillUser.NameOf"/>) are those its working
    /// upgrades give it.
    /// </summary>
    public sealed class SkillTooltip
    {
        private readonly Tooltip _tooltip;
        private readonly ContentAssetIndex _assets;
        private readonly ContentFacts _facts;
        private readonly StringBuilder _body = new StringBuilder();

        public SkillTooltip(Tooltip tooltip, ContentAssetIndex assets, ContentFacts facts)
        {
            _tooltip = tooltip;
            _assets = assets;
            _facts = facts;
        }

        /// <param name="over">The rect the tooltip stands over.</param>
        /// <param name="level">The level it tells: the one the character knows, or on Learn the one it would reach.</param>
        /// <param name="user">What the character the bar or the window shows brings to its skills.</param>
        /// <param name="lacksMana">The character's mana is short of what a use costs: that line is in the warning color.</param>
        /// <param name="isWaitingForMana">A switched-on toggle that waits for mana: it says at how much it wakes.</param>
        /// <param name="needs">Said last, as markup (<see cref="RawText"/> round the content's words): what learning or raising it takes.</param>
        public void Show(RectTransform hovered, RectTransform over, ContentId skill, int level, in SkillUser user, bool lacksMana = false, bool isWaitingForMana = false, string needs = "")
        {
            _body.Clear();
            AddLine(_facts.SkillLevel(skill, level));
            AddLine(_facts.Skill(skill, level, lacksMana, user.ShotRange, user.BonusOf(skill)));
            AddLine(isWaitingForMana ? _facts.AsleepToggle : string.Empty);
            AddDescription(skill);
            AddLine(_facts.Requirements(skill, user.Gear));
            AddLine(needs);
            _tooltip.Show(hovered, over, user.NameOf(skill, _assets), _body);
        }

        private void AddDescription(ContentId skill)
        {
            string description = _assets.SkillDescription(skill);
            if (description.Length == 0)
            {
                return;
            }

            if (_body.Length > 0)
            {
                _body.Append('\n');
            }

            // The body reads markup (the lines' colors), so the content's words go in as they are.
            default(RawText).Append(_body.Append(_facts.Markup.Description), description).Append(ColorTag.End);
        }

        private void AddLine(string line)
        {
            if (line.Length == 0)
            {
                return;
            }

            if (_body.Length > 0)
            {
                _body.Append('\n');
            }

            _body.Append(line);
        }
    }
}
