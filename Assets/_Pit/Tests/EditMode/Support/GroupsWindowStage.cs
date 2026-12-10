using System;
using System.Linq;
using Pit.Presentation.Roster;
using Pit.UI.Groups;
using Pit.UI.Windowing;
using Unity.Entities;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Pit.Tests.Support
{
    /// <summary>The shipped groups window, opened by the group panel's button, over the panel's test world.</summary>
    public sealed class GroupsWindowStage : IDisposable
    {
        public GroupsWindowStage()
        {
            Panel = new GroupPanelStage(hasGroupsWindow: true);
        }

        public GroupPanelStage Panel { get; }

        public SimTestWorld Sim => Panel.Sim;

        /// <summary>The open window; throws when none is open.</summary>
        public GroupsWindowView View => Panel.Ui.Canvas.GetComponentInChildren<GroupsWindowView>();

        /// <summary>The groups' tiles, in order.</summary>
        public GroupTileView[] Tiles => View.Tiles.Where(tile => tile.gameObject.activeSelf).ToArray();

        /// <summary>A frame, the window opened, and the frame that fills it.</summary>
        public void Open()
        {
            Panel.Refresh();
            Panel.Click(Panel.View.GroupsButton);
            Panel.Refresh();
        }

        /// <summary>The window's create view.</summary>
        public void OpenCreate()
        {
            Open();
            Click(View.AddTile.Control);
            Panel.Refresh();
        }

        /// <summary>The window's settings of a group.</summary>
        public void OpenSettings(Entity group)
        {
            Open();
            DoubleClick(Tile(group));
            Panel.Refresh();
        }

        public GroupTileView Tile(Entity group)
        {
            return Tiles.Single(tile => tile.Group == group);
        }

        public Entity HirePool(string name)
        {
            return Sim.Hire(name, "warrior");
        }

        /// <summary>The rows a list shows, in order.</summary>
        public CharacterRowView[] Shown(CharacterListView list)
        {
            return list.Rows.Where(row => row.gameObject.activeSelf).ToArray();
        }

        public CharacterRowView Row(CharacterListView list, Entity character)
        {
            return Shown(list).Single(row => row.Drawn.Character == character);
        }

        /// <summary>The row of a character without a group.</summary>
        public CharacterRowView PoolRow(Entity character)
        {
            return Row(View.Pool, character);
        }

        public void Click(Component target)
        {
            Panel.Click(target);
        }

        public void DoubleClick(Component target)
        {
            Click(target, 1);
            Click(target, 2);
        }

        /// <param name="count">Which click in a row it is.</param>
        public void Click(Component target, int count)
        {
            var pointer = Pointer(Vector2.zero);
            pointer.clickCount = count;
            ExecuteEvents.Execute(target.gameObject, pointer, ExecuteEvents.pointerClickHandler);
        }

        /// <summary>The pointer, pressed on a row, moves; returns whether letting go there is still a click.</summary>
        public bool BeginDrag(CharacterRowView row)
        {
            var pointer = Pointer(Vector2.zero);
            pointer.eligibleForClick = true;
            ExecuteEvents.Execute(row.gameObject, pointer, ExecuteEvents.beginDragHandler);
            return pointer.eligibleForClick;
        }

        /// <summary>Lets a row's drag go over something, as the input module does: the drop, then the drag's end.</summary>
        public void DropOn(CharacterRowView row, Component target, Vector2 point = default)
        {
            ExecuteEvents.Execute(target.gameObject, Pointer(point), ExecuteEvents.dropHandler);
            ExecuteEvents.Execute(row.gameObject, Pointer(point), ExecuteEvents.endDragHandler);
        }

        public void Drag(CharacterRowView row, Component target)
        {
            BeginDrag(row);
            DropOn(row, target);
        }

        public void Dispose()
        {
            Panel.Dispose();
        }

        private PointerEventData Pointer(Vector2 point)
        {
            return new PointerEventData(null) { button = PointerEventData.InputButton.Left, position = point };
        }
    }
}
