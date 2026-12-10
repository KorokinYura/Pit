using System;
using System.Collections.Generic;
using Pit.Presentation.Roster;
using Pit.UI.Common;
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
    public sealed class GroupsWindowView : MonoBehaviour
    {
        private const string PoolName = "Pool";

        [Tooltip("The tiles row, scrolled sideways.")]
        public PixelScroll TilesScroll = null!;
        [Tooltip("The first tile.")]
        public GroupTileView PoolTile = null!;
        [Tooltip("An inactive tile; the window makes the groups' tiles from it.")]
        public GroupTileView GroupTemplate = null!;
        [Tooltip("The last tile.")]
        public GroupTileView AddTile = null!;
        [Tooltip("How many characters are in groups.")]
        public TMP_Text Active = null!;
        [Tooltip("The panel the pages are on.")]
        public RectTransform Body = null!;
        public CharacterListView Pool = null!;
        public CreateGroupView Create = null!;
        [Tooltip("The dragged character's name, at the pointer.")]
        public RectTransform DragLabel = null!;
        public TMP_Text DragName = null!;

        private readonly List<GroupTileView> _tiles = new List<GroupTileView>();
        private UiConfig _config = null!;
        private Tooltip _tooltip = null!;
        private int _activeCount = -1;
        private int _activeLimit;

        /// <summary>Every group's tile made so far; those past the groups are hidden.</summary>
        public IReadOnlyList<GroupTileView> Tiles => _tiles;

        public Action<GroupsWindowPage>? PageAsked { get; set; }

        public Action<CharacterRowView>? PoolRowClicked { get; set; }

        /// <summary>One of the pool to choose from, or one chosen already.</summary>
        public Action<CharacterRowView>? CandidateClicked { get; set; }

        public Action<CharacterRowView>? DragStarted { get; set; }

        public Action<PointerEventData>? DragMoved { get; set; }

        /// <summary>After the drop, if it was let go over something.</summary>
        public Action? DragEnded { get; set; }

        /// <summary>The drag was let go over a group's tile.</summary>
        public Action<Entity>? DroppedOnGroup { get; set; }

        public Action? DroppedOnPool { get; set; }

        /// <summary>The drag was let go over the chosen ones: the index it would be inserted at.</summary>
        public Action<int>? DroppedOnMembers { get; set; }

        /// <summary>Once, before the first draw.</summary>
        public void Attach(UiConfig config, Tooltip tooltip)
        {
            _config = config;
            _tooltip = tooltip;
            Active.color = config.DigitColor;
            DragName.color = config.TextColor;
            GroupTemplate.gameObject.SetActive(false);
            PoolTile.Attach(config, tooltip);
            PoolTile.Name.SetText(PoolName);
            PoolTile.Clicked = _ => PageAsked?.Invoke(GroupsWindowPage.Pool);
            PoolTile.Dropped = _ => DroppedOnPool?.Invoke();
            AddTile.Attach(config, tooltip);
            AddTile.Clicked = _ => PageAsked?.Invoke(GroupsWindowPage.Create);
            Pool.Attach(config, tooltip);
            Create.Attach(config, tooltip);
            Wire(Pool, row => PoolRowClicked?.Invoke(row));
            Wire(Create.Candidates, row => CandidateClicked?.Invoke(row));
            Wire(Create.Members, row => CandidateClicked?.Invoke(row));
            Create.Members.Dropped = index => DroppedOnMembers?.Invoke(index);
            HideDrag();
        }

        /// <summary>Draws the tiles and a page.</summary>
        public void Draw(RosterSnapshot roster, GroupsWindowPage page, NewGroup draft)
        {
            DrawTiles(roster);
            DrawActive(roster);
            PoolTile.Control.Choose(page == GroupsWindowPage.Pool);
            AddTile.Control.Choose(page == GroupsWindowPage.Create);
            Pool.gameObject.SetActive(page == GroupsWindowPage.Pool);
            Create.gameObject.SetActive(page == GroupsWindowPage.Create);
            if (page == GroupsWindowPage.Create)
            {
                Create.Draw(roster, draft);
            }
            else
            {
                DrawPool(roster);
            }
        }

        /// <summary>A name follows the pointer until <see cref="HideDrag"/>.</summary>
        public void ShowDrag(string character)
        {
            DragName.SetText(character);
            DragLabel.gameObject.SetActive(true);
        }

        /// <summary>The name goes to the pointer.</summary>
        /// <param name="isMember">It is one of the chosen, so it can land among them.</param>
        public void MoveDrag(PointerEventData pointer, bool isMember)
        {
            // An overlay canvas's world units are screen pixels.
            DragLabel.position = pointer.position;
            if (isMember && Create.isActiveAndEnabled)
            {
                Create.Members.ShowDropLine(pointer);
            }
            else
            {
                Create.Members.HideDropLine();
            }
        }

        public void HideDrag()
        {
            DragLabel.gameObject.SetActive(false);
            Create.Members.HideDropLine();
        }

        private void DrawTiles(RosterSnapshot roster)
        {
            PoolTile.ShowCount(roster.Pool.Count);
            for (int i = 0; i < roster.Groups.Count; i++)
            {
                if (i == _tiles.Count)
                {
                    MakeTile();
                }

                var group = roster.Groups[i];
                _tiles[i].Show(group, HasDead(roster, group));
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

        private bool HasDead(RosterSnapshot roster, in RosterGroup group)
        {
            for (int i = 0; i < group.MemberCount; i++)
            {
                if (roster.MemberOf(group, i).IsDead)
                {
                    return true;
                }
            }

            return false;
        }

        private void MakeTile()
        {
            var tile = Instantiate(GroupTemplate, GroupTemplate.transform.parent, false);
            // The last one stays last.
            tile.transform.SetSiblingIndex(AddTile.transform.GetSiblingIndex());
            tile.Attach(_config, _tooltip);
            tile.Dropped = target => DroppedOnGroup?.Invoke(target.Group);
            _tiles.Add(tile);
        }

        private void Wire(CharacterListView list, Action<CharacterRowView> clicked)
        {
            list.RowClicked = clicked;
            list.RowDragStarted = row => DragStarted?.Invoke(row);
            list.RowDragMoved = pointer => DragMoved?.Invoke(pointer);
            list.RowDragEnded = () => DragEnded?.Invoke();
        }
    }
}
