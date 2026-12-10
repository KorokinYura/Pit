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
    /// The groups window: the player's groups as tiles, with the pool or the create view below. Characters are dragged
    /// between the pool and the groups, clicked to be selected, and put together into a new group. It redraws when the
    /// roster or what it shows changed; an action on anything that is gone since it was drawn does nothing.
    /// </summary>
    public sealed class GroupsWindowController : IWindow
    {
        private readonly GroupsWindowView _view;
        private readonly EntityManager _entityManager;
        private readonly RosterReader _roster;
        private readonly RosterFocus _focus;
        private readonly ISimCommandSender _commands;
        private readonly IGroupCommandSender _groupCommands;
        private readonly NewGroup _draft = new NewGroup();

        private GroupsWindowPage _page;
        private CharacterDrag _drag;
        private FixedString32Bytes _defaultName;
        // The roster drawn last, and whether something of the window's own changed since.
        private uint _version;
        private bool _isChanged;

        public GroupsWindowController(GroupsWindowView view, World world, RosterReader roster, RosterFocus focus, ISimCommandSender commands, IGroupCommandSender groupCommands)
        {
            _view = view;
            _entityManager = world.EntityManager;
            _roster = roster;
            _focus = focus;
            _commands = commands;
            _groupCommands = groupCommands;
            view.PageAsked = ShowPage;
            view.PoolRowClicked = row => _focus.ShowCharacter(row.Drawn.Character);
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
            if (version == _version && !_isChanged)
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

            _isChanged = false;
            _view.Draw(Roster, _page, _draft);
        }

        public void Close()
        {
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
            if (page == GroupsWindowPage.Create)
            {
                _draft.Clear();
                _view.Create.Name.Clear();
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
                _view.MoveDrag(pointer, _draft.Has(_drag.Character));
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

        private void ReorderDragged(int index)
        {
            _draft.Move(_drag.Character, index);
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
