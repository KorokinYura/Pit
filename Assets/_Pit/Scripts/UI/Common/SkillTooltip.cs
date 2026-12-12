using System.Text;
using Pit.Presentation;
using Pit.Sim.Content;
using UnityEngine;

namespace Pit.UI.Common
{
    /// <summary>The tooltip of a skill, wherever it is: its description, what it gives (from the content), then what the caller adds.</summary>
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
        /// <param name="more">Said last.</param>
        public void Show(RectTransform hovered, RectTransform over, ContentId skill, string more = "")
        {
            _body.Clear();
            AddLine(_assets.SkillDescription(skill));
            AddLine(_facts.Skill(skill));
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
