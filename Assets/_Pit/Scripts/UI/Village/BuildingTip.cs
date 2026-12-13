using Pit.ContentAssets;
using Pit.Presentation.Village;
using Pit.UI.Common;
using UnityEngine;

namespace Pit.UI.Village
{
    /// <summary>
    /// Names the hovered building with a window at the pointer (<see cref="UiConfig.BuildingNames"/>), in the shared
    /// <see cref="Tooltip"/> placed <see cref="UiConfig.PointerTipOffset"/> from it. Its own rect stands for what is hovered,
    /// so it hides the tooltip only while it shows it, never another's (a slot's over the village). The name is written only
    /// when the building changes, the place only when the pointer moved; a frame allocates nothing. A building whose kind
    /// has no name shows no tooltip.
    /// </summary>
    public sealed class BuildingTip
    {
        private readonly HoveredBuilding _hovered;
        private readonly Tooltip _tooltip;
        private readonly UiConfig _config;
        private readonly RectTransform _owner;
        private BuildingKind _shown;
        private Vector2 _point;

        public BuildingTip(HoveredBuilding hovered, Tooltip tooltip, UiConfig config, RectTransform owner)
        {
            _hovered = hovered;
            _tooltip = tooltip;
            _config = config;
            _owner = owner;
        }

        /// <summary>The rect that stands for the hovered building in the tooltip.</summary>
        public RectTransform Owner => _owner;

        /// <summary>Call once per frame, after the presentation loop.</summary>
        public void Refresh()
        {
            var kind = _hovered.Kind;
            var point = _hovered.Point;
            bool isOurs = _tooltip.Hovered == _owner;
            // A kind without a name (UiConfig.BuildingNames) shows nothing rather than an empty box.
            if (kind == BuildingKind.None || _config.NameOf(kind).Length == 0)
            {
                if (isOurs)
                {
                    _tooltip.Hide();
                }

                _shown = BuildingKind.None;
                return;
            }

            if (kind != _shown || !isOurs)
            {
                _tooltip.ShowAt(_owner, point, _config.NameOf(kind));
                _shown = kind;
                _point = point;
            }
            else if (point != _point)
            {
                _tooltip.MoveTo(_owner, point);
                _point = point;
            }
        }
    }
}
