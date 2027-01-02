using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Follow;
using Pit.Presentation.Input;
using Pit.Presentation.Roster;
using Pit.Presentation.Village;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Pit.UI.Common;
using Unity.Entities;
using UnityEngine;

namespace Pit.UI.Village
{
    /// <summary>
    /// Names the hovered building with a window (<see cref="UiConfig.BuildingNames"/>) or the location a hovered passage leads to at
    /// the pointer, a boss location's with its key under it and how many the selected character's group, which a right click would
    /// send, can go in with (only the key without a group), in the shared <see cref="Tooltip"/> placed
    /// <see cref="UiConfig.PointerTipOffset"/> from it. Its own rect stands for what is hovered, so it hides the tooltip only while
    /// it shows it, never another's (a slot's over the village). It is written only when what it says changes, the place only when
    /// the pointer moved; a frame allocates nothing. A building whose kind has no name shows no tooltip.
    /// </summary>
    public sealed class BuildingTip
    {
        private const int NoGroup = -1;

        private readonly HoveredBuilding _building;
        private readonly HoveredPassage _passage;
        private readonly ContentAssetIndex _assets;
        private readonly SendableLocations _locations;
        private readonly KeyCounts _keys;
        private readonly Selection _selection;
        private readonly EntityManager _entityManager;
        private readonly Tooltip _tooltip;
        private readonly UiConfig _config;
        private readonly RectTransform _owner;
        private string _shown = "";
        private ContentId _shownKey;
        private int _shownCount;
        private Vector2 _point;

        public BuildingTip(World world, HoveredBuilding building, HoveredPassage passage, Selection selection, ContentAssetIndex assets, SendableLocations locations, KeyCounts keys, Tooltip tooltip, UiConfig config, RectTransform owner)
        {
            _entityManager = world.EntityManager;
            _building = building;
            _passage = passage;
            _selection = selection;
            _assets = assets;
            _locations = locations;
            _keys = keys;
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

            var location = HoveredLocation();
            int count = location.NeedsKey ? CountFor(location.KeyId) : NoGroup;
            if (name != _shown || location.KeyId != _shownKey || count != _shownCount || !isOurs)
            {
                _tooltip.ShowAt(_owner, point, name, KeyLine(location, count));
                _shown = name;
                _shownKey = location.KeyId;
                _shownCount = count;
                _point = point;
            }
            else if (point != _point)
            {
                _tooltip.MoveTo(_owner, point);
                _point = point;
            }
        }

        /// <summary>Where the hovered passage leads; the default for none.</summary>
        private SendableLocation HoveredLocation()
        {
            if (_passage.IsAny)
            {
                var locations = _locations.All;
                for (int i = 0; i < locations.Count; i++)
                {
                    if (locations[i].Id == _passage.Target)
                    {
                        return locations[i];
                    }
                }
            }

            return default;
        }

        private string KeyLine(in SendableLocation location, int count)
        {
            if (!location.NeedsKey)
            {
                return "";
            }

            return count == NoGroup ? location.KeyName : location.KeyLine(count);
        }

        /// <summary>How many keys the group a right click would send has; <see cref="NoGroup"/> without one.</summary>
        private int CountFor(ContentId key)
        {
            var character = _selection.Selected;
            var group = _entityManager.HasComponent<GroupMember>(character) ? _entityManager.GetComponentData<GroupMember>(character).Group : Entity.Null;
            if (group == Entity.Null)
            {
                return NoGroup;
            }

            _keys.Read(group);
            return _keys.Of(key);
        }
    }
}
