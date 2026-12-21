using System.Text;
using Pit.Presentation;
using Pit.Sim.Content;
using Pit.Sim.Skills;
using UnityEngine;

namespace Pit.UI.Common
{
    /// <summary>
    /// The tooltip of a skill, wherever it is: its description, what it gives (from the content), what it needs (the lines
    /// the shown character's gear doesn't meet in the warning color; Yura, 2026-12-21), then what the caller adds.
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
        /// <param name="gear">What the character the bar or the window shows holds and wears.</param>
        /// <param name="more">Said last, as markup: the caller wraps the content's words in it (<see cref="RawText"/>).</param>
        public void Show(RectTransform hovered, RectTransform over, ContentId skill, GearTypes gear, string more = "")
        {
            _body.Clear();
            // The body reads markup (an unmet requirement's warning color), so the content's words go in as they are.
            default(RawText).Append(_body, _assets.SkillDescription(skill));

            AddLine(_facts.Skill(skill));
            AddLine(_facts.Requirements(skill, gear));
            AddLine(more);
            _tooltip.Show(hovered, over, _assets.SkillName(skill), _body);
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
