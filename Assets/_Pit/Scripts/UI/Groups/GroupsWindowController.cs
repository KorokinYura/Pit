using System.Collections.Generic;
using Pit.Commands;
using Pit.Presentation.Roster;
using Pit.Sim.Roster;
using Pit.UI.Common;
using Pit.UI.Windowing;
using Unity.Collections;
using Unity.Entities;
using UnityEngine.EventSystems;

namespace Pit.UI.Groups
{
    /// <summary>
    /// The groups window: the player's groups as tiles, with one page below: the pool, the create view, or a group's
    /// (<see cref="GroupSettingsController"/>). Characters are dragged between the pool and the groups, clicked to be
    /// selected, and put together into a new group. It redraws when the roster or what it shows changed; an action on
    /// anything that is gone since it was drawn does nothing.
    /// </summary>
    public sealed class GroupsWindowController : IWindow
    {
        private readonly GroupsWindowView _view;
        private readonly EntityManager _entityManager;
        private readonly RosterReader _roster;
        private readonly RosterFocus _focus;
        private readonly ISimCommandSender _commands;
        private readonly IGroupCommandSender _groupCommands;
        private readonly GroupSettingsController _settings;
        private readonly GroupReorders _reorders;
        private readonly NewGroup _draft = new NewGroup();

        private GroupsWindowPage _page;
        private CharacterDrag _drag;
        private FixedString32Bytes _defaultName;
        // The roster drawn last, and whether something of the window's own changed since.
        private uint _version;
        private uint _reordersVersion;
        private bool _isChanged;

        public GroupsWindowController(GroupsWindowView view, World world, RosterReader roster, RosterFocus focus, GroupReorders reorders, SendableLocations locations, ISimCommandSender commands, IGroupCommandSender groupCommands)
        {
            _view = view;
            _entityManager = world.EntityManager;
            _roster = roster;
            _focus = focus;
            _commands = commands;
            _groupCommands = groupCommands;
            _reorders = reorders;
            _settings = new GroupSettingsController(view, world, roster, reorders, locations, commands, groupCommands)
            {
                Changed = () => _isChanged = true,
            };
            view.PageAsked = ShowPage;
            view.GroupOpened = OpenGroup;
            view.CharacterClicked = row => _focus.ShowCharacter(row.Drawn.Character);
            view.CandidateClicked = ToggleCandidate;
            view.DragStarted = StartDrag;
            view.DragMoved = MoveDrag;
            view.DragEnded = StopDrag;
            view.DroppedOnGroup = MoveDragged;
            view.DroppedOnPool = () => MoveDragged(Entity.Null);
            view.DroppedOnMembers = ReorderDragged;
            view.Create.Modes.Clicked = ChooseMode;
            view.Create.CreateAsked = CreateGroup;
            Refresh();
        }

        public WindowId Id => WindowId.Groups;

        public WindowKind Kind => WindowKind.Global;

        public Entity Character => Entity.Null;

        private RosterSnapshot Roster => _roster.Snapshot.Value;

        public void Refresh()
        {
            if (!_drag.IsNone && !_drag.IsStillThere(_entityManager))
            {
                StopDrag();
            }

            uint version = _roster.Snapshot.Version;
            if (version == _version && _reorders.Version == _reordersVersion && !_isChanged)
            {
                return;
            }

            if (version != _version)
            {
                _version = version;
                _draft.Sync(Roster.Pool);
                if (_page == GroupsWindowPage.Create)
                {
                    ShowDefaultName();
                }
            }

            _reordersVersion = _reorders.Version;
            _isChanged = false;
            if (IsGroupPage)
            {
                ShowGroupPage();
            }

            Draw();
        }

        public void Close()
        {
            // A field left by the closing view renames nothing.
            _settings.Hide();
        }

        /// <summary>Goes to a group's settings; to the pool when it is gone.</summary>
        public void OpenGroup(Entity group)
        {
            _settings.Show(group);
            _page = GroupsWindowPage.Settings;
            _isChanged = true;
        }

        private bool IsGroupPage => _page == GroupsWindowPage.Settings || _page == GroupsWindowPage.Locations;

        private void Draw()
        {
            _view.Draw(Roster, _page, _settings.Group);
            if (_page == GroupsWindowPage.Create)
            {
                _view.Create.Draw(Roster, _draft);
            }
            else if (IsGroupPage)
            {
                _settings.Draw();
            }
        }

        /// <summary>The settings or the locations, or the pool when the group is gone or left.</summary>
        private void ShowGroupPage()
        {
            _page = _settings.UpdatePage();
            if (!IsGroupPage)
            {
                _settings.Hide();
            }
        }

        /// <summary>Opening the create view starts a new group.</summary>
        private void ShowPage(GroupsWindowPage page)
        {
            if (page == _page)
            {
                return;
            }

            _page = page;
            _isChanged = true;
            _settings.Hide();
            if (page == GroupsWindowPage.Create)
            {
                _draft.Clear();
                _view.Create.Clear();
                ShowDefaultName();
            }
        }

        private void ToggleCandidate(CharacterRowView row)
        {
            _draft.Toggle(row.Drawn);
            _isChanged = true;
        }

        private void ChooseMode(GroupTargetMode mode)
        {
            _draft.Mode = mode;
            _isChanged = true;
        }

        private void CreateGroup()
        {
            if (_page != GroupsWindowPage.Create || !_draft.CanBeCreated(Roster))
            {
                return;
            }

            var characters = new List<Entity>();
            foreach (var chosen in _draft.Chosen)
            {
                if (!_entityManager.Exists(chosen.Character))
                {
                    // No longer the group the player saw; the next roster drops the one that is gone.
                    return;
                }

                characters.Add(chosen.Character);
            }

            _commands.CreateGroup(characters, _draft.Mode, _view.Create.Name.Text);
            ShowPage(GroupsWindowPage.Pool);
        }

        private void StartDrag(CharacterRowView row)
        {
            _drag = new CharacterDrag(row.Drawn);
            _view.ShowDrag(row.Name.text);
        }

        private void MoveDrag(PointerEventData pointer)
        {
            // None when the dragged character is gone.
            if (!_drag.IsNone)
            {
                _view.MoveDrag(pointer, ListOf(_drag.Character));
            }
        }

        private void StopDrag()
        {
            _drag = default;
            _view.HideDrag();
        }

        /// <summary>The dragged character goes to a group or the pool (Entity.Null), unless it is there already.</summary>
        private void MoveDragged(Entity group)
        {
            bool isThere = group == Entity.Null || _entityManager.Exists(group);
            if (isThere && _drag.IsStillThere(_entityManager) && _entityManager.GetComponentData<GroupMember>(_drag.Character).Group != group)
            {
                _groupCommands.MoveMember(_drag.Character, group);
            }
        }

        /// <summary>The shown list whose order the character has a place in.</summary>
        private CharacterListView? ListOf(Entity character)
        {
            if (_page == GroupsWindowPage.Create)
            {
                return _draft.Has(character) ? _view.Create.Members : null;
            }

            return _page == GroupsWindowPage.Settings && _settings.Has(character) ? _view.Settings.Members : null;
        }

        private void ReorderDragged(int index)
        {
            if (_page == GroupsWindowPage.Settings)
            {
                _settings.Reorder(_drag.Character, index);
            }
            else
            {
                _draft.Move(_drag.Character, index);
            }

            _isChanged = true;
        }

        /// <summary>The name the simulation will give a group created without one.</summary>
        private void ShowDefaultName()
        {
            var groups = Roster.Groups;
            using var taken = new NativeHashSet<FixedString32Bytes>(groups.Count + 1, Allocator.Temp);
            for (int i = 0; i < groups.Count; i++)
            {
                taken.Add(groups[i].Name);
            }

            var name = default(GroupNames).FindDefault(taken);
            if (name != _defaultName)
            {
                _defaultName = name;
                _view.Create.Name.ShowHint(name.ToString());
            }
        }
    }
}
