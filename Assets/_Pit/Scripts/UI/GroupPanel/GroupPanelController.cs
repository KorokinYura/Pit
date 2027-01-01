using System;
using Pit.Commands;
using Pit.Presentation.Follow;
using Pit.Presentation.Input;
using Pit.Presentation.Map;
using Pit.Presentation.Roster;
using Pit.UI.Common;
using Pit.UI.Windowing;
using Unity.Entities;

namespace Pit.UI.GroupPanel
{
    /// <summary>
    /// The group panel: every frame it redraws what changed in the roster and the Quests button's mark (from the shared
    /// quests read, which runs while the quests window is closed too), and it passes the player's clicks and keys on. A click on a
    /// member is first the aimed skill's (<see cref="AimedStrike.TryStrikeMember"/>), which also hears whose entry the pointer is on.
    /// </summary>
    public sealed class GroupPanelController
    {
        private readonly GroupPanelView _view;
        private readonly RosterReader _roster;
        private readonly QuestsReader _quests;
        private readonly WatchedLocation _watched;
        private readonly Selection _selection;
        private readonly SendableLocations _locations;
        private readonly WindowStack _windows;
        private readonly Controls _controls;
        private readonly KeyNames _keys;
        private readonly HiddenEffects _hiddenEffects = new HiddenEffects();

        public GroupPanelController(GroupPanelView view, RosterReader roster, QuestsReader quests, WatchedLocation watched, Selection selection, SendableLocations locations, RosterFocus focus, ISimCommandSender commands, WindowStack windows, Controls controls, KeyNames keys, Aiming aiming, AimedStrike strike)
        {
            _view = view;
            _roster = roster;
            _quests = quests;
            _watched = watched;
            _selection = selection;
            _locations = locations;
            _windows = windows;
            _controls = controls;
            _keys = keys;
            view.HubAsked = () => commands.ObserveGroup(Entity.Null);
            view.GroupsAsked = ToggleGroups;
            view.QuestsAsked = ToggleQuests;
            view.WikiAsked = ToggleWiki;
            view.GroupClicked = focus.ShowGroup;
            view.MemberClicked = member =>
            {
                if (!strike.TryStrikeMember(member))
                {
                    focus.ShowCharacter(member);
                }
            };
            view.MemberHovered = aiming.PointAtMember;
            view.MemberRightClicked = OpenInventory;
            view.SettingsAsked = OpenSettings;
            view.EffectsToggled = _hiddenEffects.Toggle;
        }

        private bool CanOpenGroups => _windows.CanOpen(WindowId.Groups);

        private bool CanOpenQuests => _windows.CanOpen(WindowId.Quests);

        private bool CanOpenWiki => _windows.CanOpen(WindowId.Wiki);

        /// <summary>Once the input has started: the Groups, Quests and Wiki buttons' and the wrench's tooltips name their keys.</summary>
        public void NameKeys()
        {
            if (_controls.Actions != null)
            {
                _view.NameKeys(_keys.Of(_controls.Actions.Ui.OpenGroups), _keys.Of(_controls.Actions.Ui.OpenQuests), _keys.Of(_controls.Actions.Ui.OpenWiki), _keys.Of(_controls.Actions.Ui.OpenDebug));
            }
        }

        /// <summary>The dev tools, in a scope of their own, show their wrench in the header; a click on it calls <paramref name="clicked"/>.</summary>
        public void ShowTool(Action clicked)
        {
            _view.ToolAsked = clicked;
            _view.ShowTool();
        }

        /// <summary>Every frame, after the presentation.</summary>
        public void Refresh(float unscaledTime)
        {
            if (_controls.Actions != null && _controls.IsPressed(_controls.Actions.Ui.OpenGroups))
            {
                ToggleGroups();
            }

            if (_controls.Actions != null && _controls.IsPressed(_controls.Actions.Ui.OpenQuests))
            {
                ToggleQuests();
            }

            if (_controls.Actions != null && _controls.IsPressed(_controls.Actions.Ui.OpenWiki))
            {
                ToggleWiki();
            }

            _view.ShowHubButton(_locations.IsHubOpen);
            _view.ShowGroupsButton(CanOpenGroups);
            _view.ShowQuestsButton(CanOpenQuests);
            _view.ShowWikiButton(CanOpenWiki);
            _view.ShowInventoryHint(_windows.CanOpen(WindowId.Inventory));
            _view.DrawQuestsMark(_quests.Snapshot.Value.AnyReady);
            _view.Draw(_roster.Snapshot, _watched.IsLocation ? _watched.Group : Entity.Null, _selection.Selected, _hiddenEffects);
            _view.Animate(unscaledTime);
        }

        private void ToggleGroups()
        {
            if (CanOpenGroups)
            {
                _windows.Toggle(WindowId.Groups);
            }
        }

        private void ToggleQuests()
        {
            if (CanOpenQuests)
            {
                _windows.Toggle(WindowId.Quests);
            }
        }

        private void ToggleWiki()
        {
            if (CanOpenWiki)
            {
                _windows.Toggle(WindowId.Wiki);
            }
        }

        private void OpenInventory(Entity member)
        {
            _windows.TryOpen(WindowId.Inventory, member);
        }

        private void OpenSettings(Entity group)
        {
            if (CanOpenGroups && _windows.Open(WindowId.Groups) is IOpensOnGroup window)
            {
                window.OpenGroup(group);
            }
        }
    }
}
