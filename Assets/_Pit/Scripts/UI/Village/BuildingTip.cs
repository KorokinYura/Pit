using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Input;
using Pit.Presentation.Village;
using Pit.UI.Common;
using UnityEngine;

namespace Pit.UI.Village
{
    /// <summary>
    /// Names the hovered building with a window (<see cref="UiConfig.BuildingNames"/>) or the location a hovered passage leads to at
    /// the pointer, in the shared
    /// <see cref="Tooltip"/> placed <see cref="UiConfig.PointerTipOffset"/> from it. Its own rect stands for what is hovered,
    /// so it hides the tooltip only while it shows it, never another's (a slot's over the village). The name is written only
    /// when it changes, the place only when the pointer moved; a frame allocates nothing. A building whose kind
    /// has no name shows no tooltip.
    /// </summary>
    public sealed class BuildingTip
    {
        private readonly HoveredBuilding _building;
        private readonly HoveredPassage _passage;
        private readonly ContentAssetIndex _assets;
        private readonly Tooltip _tooltip;
        private readonly UiConfig _config;
        private readonly RectTransform _owner;
        private string _shown = "";
        private Vector2 _point;

        public BuildingTip(HoveredBuilding building, HoveredPassage passage, ContentAssetIndex assets, Tooltip tooltip, UiConfig config, RectTransform owner)
        {
            _building = building;
            _passage = passage;
            _assets = assets;
            _tooltip = tooltip;
            _config = config;
            _owner = owner;
        }

        /// <summary>The rect that stands for what is hovered in the tooltip.</summary>
        public RectTransform Owner => _owner;

        /// <summary>Call once per frame, after the presentation loop.</summary>
        public void Refresh()
        {
            string name = _passage.IsAny ? _assets.LocationName(_passage.Target) : _config.NameOf(_building.Kind);
            var point = _passage.IsAny ? _passage.Point : _building.Point;
            bool isOurs = _tooltip.Hovered == _owner;
            // A kind without a name (UiConfig.BuildingNames) shows nothing rather than an empty box.
            if (name.Length == 0)
            {
                if (isOurs)
                {
                    _tooltip.Hide();
                }

                _shown = "";
                return;
            }

            if (name != _shown || !isOurs)
            {
                _tooltip.ShowAt(_owner, point, name);
                _shown = name;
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
