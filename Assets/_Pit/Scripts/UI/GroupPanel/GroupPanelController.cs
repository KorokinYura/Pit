using Pit.Commands;
using Pit.Presentation.Follow;
using Pit.Presentation.Input;
using Pit.Presentation.Map;
using Pit.Presentation.Roster;
using Pit.UI.Windowing;
using Unity.Entities;

namespace Pit.UI.GroupPanel
{
    /// <summary>
    /// The group panel: every frame it redraws what changed in the roster, and it turns the player's clicks into what is
    /// watched and selected. A click acts on the group as the player saw it, unless it or its member is gone since.
    /// </summary>
    public sealed class GroupPanelController
    {
        private readonly GroupPanelView _view;
        private readonly EntityManager _entityManager;
        private readonly RosterReader _roster;
        private readonly WatchedLocation _watched;
        private readonly Selection _selection;
        private readonly CameraRig _camera;
        private readonly ISimCommandSender _commands;
        private readonly WindowStack _windows;
        private readonly Controls _controls;

        public GroupPanelController(GroupPanelView view, World world, RosterReader roster, WatchedLocation watched, Selection selection, CameraRig camera, ISimCommandSender commands, WindowStack windows, Controls controls)
        {
            _view = view;
            _entityManager = world.EntityManager;
            _roster = roster;
            _watched = watched;
            _selection = selection;
            _camera = camera;
            _commands = commands;
            _windows = windows;
            _controls = controls;
            view.HubAsked = () => _commands.ObserveGroup(Entity.Null);
            view.GroupsAsked = OpenGroups;
            view.GroupClicked = WatchGroup;
            view.MemberClicked = ShowMember;
        }

        private bool CanOpenGroups => _windows.CanOpen(WindowId.Groups);

        /// <summary>Every frame, after the presentation.</summary>
        public void Refresh()
        {
            if (_controls.Actions != null && _controls.Actions.Ui.OpenGroups.WasPerformedThisFrame())
            {
                OpenGroups();
            }

            _view.ShowGroupsButton(CanOpenGroups);
            _view.Draw(_roster.Snapshot, _watched.IsLocation ? _watched.Group : Entity.Null);
        }

        private void OpenGroups()
        {
            if (CanOpenGroups)
            {
                _windows.Open(WindowId.Groups);
            }
        }

        /// <summary>A group in a location is watched; one in the hub shows its first member that isn't fallen there.</summary>
        private void WatchGroup(Entity entity)
        {
            if (!TryFindGroup(entity, out var group))
            {
                return;
            }

            if (group.IsInHub)
            {
                ShowHub();
                Pick(FirstNotFallen(group));
            }
            else if (!IsWatched(entity))
            {
                _commands.ObserveGroup(entity);
            }
        }

        /// <summary>Selects a member where it is (in a location the camera follows it again), watching its group or the hub first when
        /// they aren't; a dead one is only looked at.</summary>
        private void ShowMember(Entity character)
        {
            if (!TryFindMember(character, out var group, out var member))
            {
                return;
            }

            if (IsWatched(group.Group))
            {
                if (_selection.TrySelect(character))
                {
                    _camera.Follow();
                }

                return;
            }

            if (group.IsInHub)
            {
                ShowHub();
            }
            else
            {
                _commands.ObserveGroup(group.Group);
            }

            if (!member.IsDead)
            {
                Pick(character);
            }
        }

        private bool IsWatched(Entity group)
        {
            return _watched.IsLocation && _watched.Group == group;
        }

        private void ShowHub()
        {
            if (_watched.IsLocation)
            {
                _commands.ObserveGroup(Entity.Null);
            }
        }

        private void Pick(Entity character)
        {
            if (_entityManager.Exists(character))
            {
                _selection.Pick(character);
            }
        }

        private Entity FirstNotFallen(in RosterGroup group)
        {
            for (int i = 0; i < group.MemberCount; i++)
            {
                var member = _roster.Snapshot.Value.MemberOf(group, i);
                if (!member.IsDead)
                {
                    return member.Character;
                }
            }

            return Entity.Null;
        }

        /// <summary>The group as drawn; false when it is gone since.</summary>
        private bool TryFindGroup(Entity entity, out RosterGroup found)
        {
            var groups = _roster.Snapshot.Value.Groups;
            for (int i = 0; i < groups.Count; i++)
            {
                if (groups[i].Group == entity)
                {
                    found = groups[i];
                    return _entityManager.Exists(entity);
                }
            }

            found = default;
            return false;
        }

        /// <summary>A member as drawn, with its group; false when either is gone since.</summary>
        private bool TryFindMember(Entity character, out RosterGroup group, out RosterCharacter member)
        {
            var roster = _roster.Snapshot.Value;
            for (int i = 0; i < roster.Groups.Count; i++)
            {
                group = roster.Groups[i];
                for (int k = 0; k < group.MemberCount; k++)
                {
                    member = roster.MemberOf(group, k);
                    if (member.Character == character)
                    {
                        return _entityManager.Exists(character) && _entityManager.Exists(group.Group);
                    }
                }
            }

            group = default;
            member = default;
            return false;
        }
    }
}
