using System;
using System.Collections.Generic;
using Pit.Presentation.Roster;
using Pit.UI.Common;
using Pit.UI.Windowing;
using TMPro;
using Unity.Entities;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Pit.UI.Groups
{
    /// <summary>
    /// The groups window's content, on its prefab: the tiles row, the count of active characters and the page below. It
    /// tells <see cref="GroupsWindowController"/> what the player did; it decides nothing.
    /// </summary>
    public sealed class GroupsWindowView : MonoBehaviour, IViewReset
    {
        private const string PoolName = "Pool";

        [Tooltip("The groups' tiles, scrolled sideways.")]
        public PixelScroll TilesScroll = null!;
        [Tooltip("Left of the tiles row.")]
        public GroupTileView PoolTile = null!;
        [Tooltip("An inactive tile; the window makes the groups' tiles from it.")]
        public GroupTileView GroupTemplate = null!;
        [Tooltip("Right of the tiles row.")]
        public GroupTileView AddTile = null!;
        [Tooltip("How many characters are in groups.")]
        public TMP_Text Active = null!;
        [Tooltip("The panel the pages are on.")]
        public RectTransform Body = null!;
        public CharacterListView Pool = null!;
        public CreateGroupView Create = null!;
        public GroupSettingsView Settings = null!;
        public LocationListView Locations = null!;

        private readonly List<GroupTileView> _tiles = new List<GroupTileView>();
        private UiConfig _config = null!;
        private Tooltip _tooltip = null!;
        private int _activeCount = -1;
        private int _activeLimit;

        /// <summary>Every group's tile made so far; those past the groups are hidden.</summary>
        public IReadOnlyList<GroupTileView> Tiles => _tiles;

        public Action<GroupsWindowPage>? PageAsked { get; set; }

        /// <summary>A group's tile was clicked.</summary>
        public Action<Entity>? GroupOpened { get; set; }

        /// <summary>A character of the pool or a member of the shown group.</summary>
        public Action<CharacterRowView>? CharacterClicked { get; set; }

        /// <summary>A character of any list.</summary>
        public Action<CharacterRowView>? CharacterRightClicked { get; set; }

        /// <summary>One of the pool to choose from, or one chosen already.</summary>
        public Action<CharacterRowView>? CandidateClicked { get; set; }

        public Action<CharacterRowView>? DragStarted { get; set; }

        public Action<PointerEventData>? DragMoved { get; set; }

        /// <summary>Let go over an object, or over none; after the drop, if it was let go over something that hears of it.</summary>
        public Action<GameObject?>? DragEnded { get; set; }

        /// <summary>A group's tile was made.</summary>
        public Action<GroupTileView>? TileMade { get; set; }

        /// <summary>Something dragged was let go over a group's tile or the Pool's.</summary>
        public Action<GroupTileView>? DroppedOnTile { get; set; }

        /// <summary>Something dragged was let go over the chosen ones or the shown group's members: the index it would be inserted at.</summary>
        public Action<int>? DroppedOnMembers { get; set; }

        /// <summary>Once, when the view is made.</summary>
        public void Attach(UiConfig config, Tooltip tooltip)
        {
            _config = config;
            _tooltip = tooltip;
            Active.color = config.DigitColor;
            GroupTemplate.gameObject.SetActive(false);
            PoolTile.Attach(config, tooltip);
            PoolTile.Name.SetText(PoolName);
            PoolTile.Clicked = _ => PageAsked?.Invoke(GroupsWindowPage.Pool);
            PoolTile.Dropped = tile => DroppedOnTile?.Invoke(tile);
            AddTile.Attach(config, tooltip);
            AddTile.Clicked = _ => PageAsked?.Invoke(GroupsWindowPage.Create);
            // A row's tooltip would cover the rows by it.
            var window = (RectTransform)transform;
            Pool.Attach(config, tooltip, window);
            Create.Attach(config, tooltip, window);
            Settings.Attach(config, tooltip, window);
            Locations.Attach(config, tooltip, window);
            Wire(Pool, row => CharacterClicked?.Invoke(row));
            Wire(Create.Candidates, row => CandidateClicked?.Invoke(row));
            Wire(Create.Members, row => CandidateClicked?.Invoke(row));
            Create.Members.Dropped = index => DroppedOnMembers?.Invoke(index);
            Wire(Settings.Members, row => CharacterClicked?.Invoke(row));
            Settings.Members.Dropped = index => DroppedOnMembers?.Invoke(index);
            HideDropLines();
        }

        /// <summary>Nothing of the last opening: no tile, list or count drawn, nothing chosen, every list at its start.</summary>
        public void Forget()
        {
            _activeCount = -1;
            _activeLimit = 0;
            PageAsked = null;
            GroupOpened = null;
            CharacterClicked = null;
            CharacterRightClicked = null;
            CandidateClicked = null;
            DragStarted = null;
            DragMoved = null;
            DragEnded = null;
            TileMade = null;
            DroppedOnTile = null;
            DroppedOnMembers = null;
            PoolTile.Forget();
            AddTile.Forget();
            foreach (var tile in _tiles)
            {
                tile.Forget();
                tile.Hide();
            }

            TilesScroll.Rewind();
            Pool.Forget();
            Create.Forget();
            Settings.Forget();
            Locations.Forget();
        }

        /// <summary>Draws the tiles and shows a page; the pool is drawn with it.</summary>
        /// <param name="shownGroup">The group the page is about; <see cref="Entity.Null"/> for none.</param>
        public void Draw(RosterSnapshot roster, GroupsWindowPage page, Entity shownGroup)
        {
            DrawTiles(roster, shownGroup);
            DrawActive(roster);
            PoolTile.Control.Choose(page == GroupsWindowPage.Pool);
            AddTile.Control.Choose(page == GroupsWindowPage.Create);
            Pool.gameObject.SetActive(page == GroupsWindowPage.Pool);
            Create.gameObject.SetActive(page == GroupsWindowPage.Create);
            Settings.gameObject.SetActive(page == GroupsWindowPage.Settings);
            Locations.gameObject.SetActive(page == GroupsWindowPage.Locations);
            if (page == GroupsWindowPage.Pool)
            {
                DrawPool(roster);
            }
        }

        /// <summary>Shows where a drag at the pointer would land in a list, until <see cref="HideDropLines"/>.</summary>
        /// <param name="list">The list it can be moved within; null for none.</param>
        public void MoveDropLines(PointerEventData pointer, CharacterListView? list)
        {
            MoveDropLine(Create.Members, list, pointer);
            MoveDropLine(Settings.Members, list, pointer);
        }

        public void HideDropLines()
        {
            Create.Members.HideDropLine();
            Settings.Members.HideDropLine();
        }

        private void MoveDropLine(CharacterListView list, CharacterListView? target, PointerEventData pointer)
        {
            if (list == target)
            {
                list.ShowDropLine(pointer);
            }
            else
            {
                list.HideDropLine();
            }
        }

        private void DrawTiles(RosterSnapshot roster, Entity shownGroup)
        {
            PoolTile.ShowCount(roster.Pool.Count);
            for (int i = 0; i < roster.Groups.Count; i++)
            {
                if (i == _tiles.Count)
                {
                    MakeTile();
                }

                var group = roster.Groups[i];
                _tiles[i].Show(group, roster.HasDead(group));
                _tiles[i].Control.Choose(group.Group == shownGroup);
            }

            for (int i = roster.Groups.Count; i < _tiles.Count; i++)
            {
                _tiles[i].Hide();
            }
        }

        private void DrawActive(RosterSnapshot roster)
        {
            if (roster.ActiveCount != _activeCount || roster.ActiveLimit != _activeLimit)
            {
                _activeCount = roster.ActiveCount;
                _activeLimit = roster.ActiveLimit;
                Active.SetText("Active: {0} / {1}", (float)_activeCount, _activeLimit);
            }
        }

        private void DrawPool(RosterSnapshot roster)
        {
            for (int i = 0; i < roster.Pool.Count; i++)
            {
                Pool.Show(i, roster.Pool[i], false);
            }

            Pool.EndAt(roster.Pool.Count);
        }

        /// <summary>Whether the characters' tooltips say how to open the inventory.</summary>
        public void ShowInventoryHint(bool hasInventory)
        {
            Pool.ShowInventoryHint(hasInventory);
            Create.Candidates.ShowInventoryHint(hasInventory);
            Create.Members.ShowInventoryHint(hasInventory);
            Settings.Members.ShowInventoryHint(hasInventory);
        }

        private void MakeTile()
        {
            var tile = Instantiate(GroupTemplate, GroupTemplate.transform.parent, false);
            tile.Attach(_config, _tooltip);
            tile.Clicked = clicked => GroupOpened?.Invoke(clicked.Group);
            tile.Dropped = target => DroppedOnTile?.Invoke(target);
            _tiles.Add(tile);
            TileMade?.Invoke(tile);
        }

        private void Wire(CharacterListView list, Action<CharacterRowView> clicked)
        {
            list.RowClicked = clicked;
            list.RowRightClicked = row => CharacterRightClicked?.Invoke(row);
            list.RowDragStarted = row => DragStarted?.Invoke(row);
            list.RowDragMoved = pointer => DragMoved?.Invoke(pointer);
            list.RowDragEnded = over => DragEnded?.Invoke(over);
        }
    }
}
