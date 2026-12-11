using Pit.Presentation;
using Pit.Sim.Content;
using UnityEngine;

namespace Pit.UI.Common
{
    /// <summary>The tooltip of a skill, wherever it is.</summary>
    public sealed class SkillTooltip
    {
        private readonly Tooltip _tooltip;
        private readonly ContentAssetIndex _assets;

        public SkillTooltip(Tooltip tooltip, ContentAssetIndex assets)
        {
            _tooltip = tooltip;
            _assets = assets;
        }

        /// <param name="over">The rect the tooltip stands over.</param>
        public void Show(RectTransform hovered, RectTransform over, ContentId skill)
        {
            _tooltip.Show(hovered, over, _assets.SkillName(skill), _assets.SkillDescription(skill));
        }
    }
}
