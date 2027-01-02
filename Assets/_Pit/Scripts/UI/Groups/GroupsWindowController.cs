using System.Collections.Generic;
using Pit.Commands;
using Pit.Presentation.Roster;
using Pit.Sim.Roster;
using Pit.UI.Common;
using Pit.UI.Windowing;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Pit.UI.Groups
{
    /// <summary>
    /// The groups window: the player's groups as tiles, with one page below: the pool, the create view, or a group's
    /// (<see cref="GroupSettingsController"/>). Characters are dragged between the pool and the groups, clicked to be
    /// selected, and put together into a new group. It redraws when the roster or what it shows changed; an action on
    /// anything that is gone since it was drawn does nothing.
    /// </summary>
    public sealed class GroupsWindowController : IWindow, IDragSource, IOpensOnGroup
    {
        private readonly GroupsWindowView _view;
        private readonly EntityManager _entityManager;
        private readonly RosterReader _roster;
        private readonly RosterFocus _focus;
        private readonly ISimCommandSender _commands;
        private readonly IGroupCommandSender _groupCommands;
        private readonly GroupSettingsController _settings;
        private readonly GroupReorders _reorders;
        private readonly SendableLocations _locations;
        private readonly UiDrag _drag;
        private readonly IWindowOpener _windows;
        private readonly NewGroup _draft = new NewGroup();
        private readonly Dictionary<GroupTileView, IDropTarget> _tiles = new Dictionary<GroupTileView, IDropTarget>();

        private GroupsWindowPage _page;
        private bool _isClosed;
        private FixedString32Bytes _defaultName;
        // The roster, the reorders and the locations drawn last, and whether something of the window's own changed since.
        private uint _version;
        private uint _reordersVersion;
        private uint _locationsVersion;
        private bool _isChanged;

        public GroupsWindowController(GroupsWindowView view, World world, RosterReader roster, RosterFocus focus, GroupReorders reorders, SendableLocations locations, KeyCounts keys, ISimCommandSender commands, IGroupCommandSender groupCommands, UiDrag drag, ConfirmDialog confirm, IWindowOpener windows)
        {
            _view = view;
            _entityManager = world.EntityManager;
            _roster = roster;
            _focus = focus;
            _commands = commands;
            _groupCommands = groupCommands;
            _reorders = reorders;
            _locations = locations;
            _drag = drag;
            _windows = windows;
            _settings = new GroupSettingsController(view, world, roster, reorders, locations, keys, commands, groupCommands, confirm)
            {
                Changed = () => _isChanged = true,
            };
            view.PageAsked = ShowPage;
            view.GroupOpened = OpenGroup;
            view.CharacterClicked = row => _focus.ShowCharacter(row.Drawn.Character);
            view.CharacterRightClicked = OpenInventory;
            view.CandidateClicked = ToggleCandidate;
            view.DragStarted = StartDrag;
            view.DragMoved = MoveDrag;
            view.DragEnded = drag.Release;
            view.DroppedOnTile = tile => drag.DropOn(_tiles[tile]);
            view.DroppedOnMembers = index => drag.DropOn(new MembersTarget(this, index));
            view.Create.Modes.Clicked = ChooseMode;
            view.Create.CreateAsked = CreateGroup;
            Sync();
            // Last: a window that couldn't be made leaves no target behind.
            AddTarget(view.PoolTile);
            foreach (var tile in view.Tiles)
            {
                AddTarget(tile);
            }

            view.TileMade = AddTarget;
        }

        public WindowId Id => WindowId.Groups;

        public WindowKind Kind => WindowKind.Global;

        public Entity Character => Entity.Null;

        private RosterSnapshot Roster => _roster.Snapshot.Value;

        public void Refresh(float now)
        {
            Sync();
        }

        private void Sync()
        {
            _view.ShowInventoryHint(_windows.CanOpen(WindowId.Inventory));
            uint version = _roster.Snapshot.Version;
            if (version == _version && _reorders.Version == _reordersVersion && _locations.Version == _locationsVersion && !_isChanged && !_settings.HasNewKeyCount())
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
            _locationsVersion = _locations.Version;
            _isChanged = false;
            if (IsGroupPage)
            {
                ShowGroupPage();
            }

            Draw();
        }

        /// <summary>The dragged character is still the one that was drawn.</summary>
        public bool IsStillValid => !_isClosed && _drag.Payload.Dragged.IsStillThere(_entityManager);

        public bool IsOver(GameObject hovered)
        {
            return !_isClosed && hovered.transform.IsChildOf(_view.transform);
        }

        public void Ended(in DragPayload payload, DragEnd end)
        {
            if (!_isClosed)
            {
                _view.HideDropLines();
            }
        }

        public void Close()
        {
            _isClosed = true;
            foreach (var tile in _tiles.Values)
            {
                _drag.Remove(tile);
            }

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

        private void OpenInventory(CharacterRowView row)
        {
            _windows.TryOpen(WindowId.Inventory, row.Drawn.Character);
        }

        private void StartDrag(CharacterRowView row)
        {
            _drag.Start(this, row.gameObject, new DragPayload(new CharacterDrag(row.Drawn)), row.Name.text);
        }

        private void MoveDrag(PointerEventData pointer)
        {
            // Off when the dragged character is gone.
            if (_drag.IsOn)
            {
                _drag.MoveTo(pointer.position);
                _view.MoveDropLines(pointer, ListOf(_drag.Payload.Character));
            }
        }

        private void AddTarget(GroupTileView tile)
        {
            var target = new TileTarget(this, tile);
            _tiles.Add(tile, target);
            _drag.Add(target);
        }

        /// <summary>Whether a dragged character can go to a group or the pool (Entity.Null): it isn't there already.</summary>
        private bool CanMove(in DragPayload payload, Entity group)
        {
            return payload.Kind == DragKind.Character
                && (group == Entity.Null || _entityManager.Exists(group))
                && payload.Dragged.IsStillThere(_entityManager)
                && _entityManager.GetComponentData<GroupMember>(payload.Character).Group != group;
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

        private void Reorder(Entity character, int index)
        {
            if (_page == GroupsWindowPage.Settings)
            {
                _settings.Reorder(character, index);
            }
            else
            {
                _draft.Move(character, index);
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

        /// <summary>A tile, as a dragged character finds it: it goes to the tile's group, or to the pool.</summary>
        private sealed class TileTarget : IDropTarget
        {
            private readonly GroupsWindowController _window;
            private readonly GroupTileView _tile;

            public TileTarget(GroupsWindowController window, GroupTileView tile)
            {
                _window = window;
                _tile = tile;
            }

            public bool Accepts(in DragPayload payload)
            {
                return _window.CanMove(payload, _tile.Group);
            }

            public void Light(bool isLit)
            {
                _tile.Control.Light(isLit);
            }

            public void Drop(in DragPayload payload)
            {
                if (Accepts(payload))
                {
                    _window._groupCommands.MoveMember(payload.Character, _tile.Group);
                }
            }
        }

        /// <summary>A place in the shown list with an order, as one of its characters let go there finds it. The drop line is its light.</summary>
        private sealed class MembersTarget : IDropTarget
        {
            private readonly GroupsWindowController _window;
            private readonly int _index;

            public MembersTarget(GroupsWindowController window, int index)
            {
                _window = window;
                _index = index;
            }

            public bool Accepts(in DragPayload payload)
            {
                return payload.Kind == DragKind.Character && _window.ListOf(payload.Character) != null;
            }

            public void Light(bool isLit)
            {
            }

            public void Drop(in DragPayload payload)
            {
                if (Accepts(payload))
                {
                    _window.Reorder(payload.Character, _index);
                }
            }
        }
    }
}
