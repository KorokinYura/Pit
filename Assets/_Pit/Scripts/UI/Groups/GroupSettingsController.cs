using System;
using Pit.Commands;
using Pit.Presentation.Roster;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Pit.UI.Common;
using Unity.Entities;

namespace Pit.UI.Groups
{
    /// <summary>
    /// The groups window's part about one group: its settings and, after Send, the locations it can be sent to. An action
    /// on a group that is gone since it was drawn does nothing.
    /// </summary>
    public sealed class GroupSettingsController
    {
        private readonly GroupsWindowView _view;
        private readonly EntityManager _entityManager;
        private readonly RosterReader _roster;
        private readonly SendableLocations _locations;
        private readonly KeyCounts _keys;
        private readonly ISimCommandSender _commands;
        private readonly IGroupCommandSender _groupCommands;
        private readonly GroupReorders _reorders;
        private readonly ConfirmDialog _confirm;
        private bool _isChoosingLocation;
        private uint _drawnKeys;

        public GroupSettingsController(GroupsWindowView view, World world, RosterReader roster, GroupReorders reorders, SendableLocations locations, KeyCounts keys, ISimCommandSender commands, IGroupCommandSender groupCommands, ConfirmDialog confirm)
        {
            _view = view;
            _entityManager = world.EntityManager;
            _roster = roster;
            _locations = locations;
            _keys = keys;
            _commands = commands;
            _groupCommands = groupCommands;
            _reorders = reorders;
            _confirm = confirm;
            var settings = view.Settings;
            settings.BackAsked = Leave;
            settings.Name.Edited = Rename;
            settings.Modes.Clicked = SetMode;
            settings.SendAsked = () => ChooseLocation(true);
            settings.RecallAsked = Recall;
            settings.RejoinAsked = Rejoin;
            settings.DisbandAsked = AskToDisband;
            view.Locations.BackAsked = () => ChooseLocation(false);
            view.Locations.Chosen = Send;
        }

        /// <summary>The player did something that changes what is shown.</summary>
        public Action? Changed { get; set; }

        /// <summary>The group shown; <see cref="Entity.Null"/> for none.</summary>
        public Entity Group { get; private set; }

        private RosterSnapshot Roster => _roster.Snapshot.Value;

        public void Show(Entity group)
        {
            Group = group;
            _isChoosingLocation = false;
        }

        /// <summary>No group is shown any more.</summary>
        public void Hide()
        {
            Show(Entity.Null);
        }

        /// <summary>Follows the roster to the page that shows the group: the locations only while it can be sent; the pool when it is gone.</summary>
        public GroupsWindowPage UpdatePage()
        {
            if (!Roster.TryFindGroup(Group, out var group))
            {
                return GroupsWindowPage.Pool;
            }

            _isChoosingLocation &= group.IsInHub;
            return _isChoosingLocation ? GroupsWindowPage.Locations : GroupsWindowPage.Settings;
        }

        /// <summary>Whether a key count that the shown locations say has changed since they were drawn.</summary>
        public bool HasNewKeyCount()
        {
            if (!_isChoosingLocation)
            {
                return false;
            }

            _keys.Read(Group);
            return _keys.Version != _drawnKeys;
        }

        /// <summary>Draws the page it is on.</summary>
        public void Draw()
        {
            if (!Roster.TryFindGroup(Group, out var group))
            {
                return;
            }

            if (_isChoosingLocation)
            {
                _keys.Read(Group);
                _drawnKeys = _keys.Version;
                _view.Locations.Draw(group.Name, _locations.All, _keys);
            }
            else
            {
                _view.Settings.Draw(Roster, group, _locations.IsHubOpen, _reorders.NewestOf(Group));
            }
        }

        /// <summary>Whether the character can be dragged within the shown group's list.</summary>
        public bool Has(Entity character)
        {
            return Group != Entity.Null
                && _entityManager.HasComponent<GroupMember>(character)
                && _entityManager.GetComponentData<GroupMember>(character).Group == Group;
        }

        /// <summary>A member was let go at an index of the list.</summary>
        public void Reorder(Entity member, int index)
        {
            if (IsThere() && Roster.TryFindGroup(Group, out var group))
            {
                _reorders.Move(group, member, index);
            }
        }

        private bool IsThere()
        {
            return _entityManager.Exists(Group);
        }

        private void Leave()
        {
            Hide();
            Changed?.Invoke();
        }

        private void ChooseLocation(bool isChoosing)
        {
            _isChoosingLocation = isChoosing;
            Changed?.Invoke();
        }

        private void Send(ContentId location)
        {
            // A second click, before the list is gone, sends nothing.
            if (!_isChoosingLocation)
            {
                return;
            }

            ChooseLocation(false);
            if (IsThere())
            {
                _commands.SendGroup(Group, location);
            }
        }

        /// <summary>A blank name and the one it has already change nothing; a name may have spaces around it, as the simulation drops them.</summary>
        private void Rename(string typed)
        {
            var names = default(GroupNames);
            var name = names.Trim(names.Cut(typed));
            bool isKnown = Roster.TryFindGroup(Group, out var group);
            if (!isKnown || name.IsEmpty || name == group.Name)
            {
                _view.Settings.Name.Restore();
            }
            else if (IsThere())
            {
                _groupCommands.RenameGroup(Group, name.ToString());
            }
        }

        private void SetMode(GroupTargetMode mode)
        {
            if (IsThere())
            {
                _commands.SetGroupTargetMode(Group, mode);
            }
        }

        private void Recall()
        {
            if (IsThere())
            {
                _commands.RecallGroup(Group);
            }
        }

        private void Rejoin()
        {
            if (IsThere())
            {
                _commands.RejoinGroup(Group);
            }
        }

        private void AskToDisband()
        {
            if (Roster.TryFindGroup(Group, out var group))
            {
                _confirm.Ask(_view.Settings, "Disband", $"Disband {group.Name}?", () => Disband(group.Group));
            }
        }

        /// <summary>Only the group that was asked about, and only while it is still in the hub.</summary>
        private void Disband(Entity group)
        {
            if (group != Group || !IsThere() || _entityManager.GetComponentData<Group>(group).Location != Entity.Null)
            {
                return;
            }

            _commands.DisbandGroup(group);
            Leave();
        }
    }
}
