using Pit.Commands;
using Pit.Presentation.Input;
using Pit.Presentation.Map;
using Pit.Presentation.Roster;
using Pit.UI.Common;
using Pit.UI.Groups;
using Pit.UI.Windowing;
using Unity.Entities;

namespace Pit.UI.GroupPanel
{
    /// <summary>
    /// The group panel: every frame it redraws what changed in the roster, and it passes the player's clicks on.
    /// </summary>
    public sealed class GroupPanelController
    {
        private readonly GroupPanelView _view;
        private readonly RosterReader _roster;
        private readonly WatchedLocation _watched;
        private readonly WindowStack _windows;
        private readonly Controls _controls;
        private readonly KeyNames _keys;
        private readonly HiddenEffects _hiddenEffects = new HiddenEffects();

        public GroupPanelController(GroupPanelView view, RosterReader roster, WatchedLocation watched, RosterFocus focus, ISimCommandSender commands, WindowStack windows, Controls controls, KeyNames keys)
        {
            _view = view;
            _roster = roster;
            _watched = watched;
            _windows = windows;
            _controls = controls;
            _keys = keys;
            view.HubAsked = () => commands.ObserveGroup(Entity.Null);
            view.GroupsAsked = ToggleGroups;
            view.GroupClicked = focus.ShowGroup;
            view.MemberClicked = focus.ShowCharacter;
            view.MemberRightClicked = OpenInventory;
            view.SettingsAsked = OpenSettings;
            view.EffectsToggled = _hiddenEffects.Toggle;
        }

        private bool CanOpenGroups => _windows.CanOpen(WindowId.Groups);

        /// <summary>Once the input has started: the Groups button's tooltip names its key.</summary>
        public void NameKeys()
        {
            if (_controls.Actions != null)
            {
                _view.NameKeys(_keys.Of(_controls.Actions.Ui.OpenGroups));
            }
        }

        /// <summary>Every frame, after the presentation.</summary>
        public void Refresh()
        {
            if (_controls.Actions != null && _controls.IsPressed(_controls.Actions.Ui.OpenGroups))
            {
                ToggleGroups();
            }

            _view.ShowGroupsButton(CanOpenGroups);
            _view.Draw(_roster.Snapshot, _watched.IsLocation ? _watched.Group : Entity.Null, _hiddenEffects);
        }

        private void ToggleGroups()
        {
            if (CanOpenGroups)
            {
                _windows.Toggle(WindowId.Groups);
            }
        }

        private void OpenInventory(Entity member)
        {
            _windows.TryOpen(WindowId.Inventory, member);
        }

        private void OpenSettings(Entity group)
        {
            if (CanOpenGroups)
            {
                ((GroupsWindowController)_windows.Open(WindowId.Groups)).OpenGroup(group);
            }
        }
    }
}
