using System;
using System.Collections.Generic;
using Pit.Presentation.Roster;
using Pit.UI.Common;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Pit.UI.Groups
{
    /// <summary>
    /// A scrolled list of characters. It makes its rows on demand and reuses them, and it says where in the list a drag
    /// was let go. It decides nothing.
    /// </summary>
    public sealed class CharacterListView : MonoBehaviour, IDropHandler
    {
        public PixelScroll Scroll = null!;
        [Tooltip("Lays out the rows.")]
        public GridLayoutGroup Grid = null!;
        [Tooltip("An inactive row; the list makes its rows from it.")]
        public CharacterRowView Template = null!;
        [Tooltip("Where a dragged row lands; the layout leaves it alone.")]
        public RectTransform DropLine = null!;

        private readonly List<CharacterRowView> _rows = new List<CharacterRowView>();
        private UiConfig _config = null!;
        private Tooltip _tooltip = null!;
        private RectTransform _beside = null!;
        private int _shown;
        private bool _hasInventory;

        /// <summary>Every row made so far; those past the characters are hidden.</summary>
        public IReadOnlyList<CharacterRowView> Rows => _rows;

        public Action<CharacterRowView>? RowClicked { get; set; }

        public Action<CharacterRowView>? RowRightClicked { get; set; }

        public Action<CharacterRowView>? RowDragStarted { get; set; }

        public Action<PointerEventData>? RowDragMoved { get; set; }

        public Action<GameObject?>? RowDragEnded { get; set; }

        /// <summary>A drag was let go on the list: the index it would be inserted at.</summary>
        public Action<int>? Dropped { get; set; }

        private RectTransform Content => Scroll.content;

        private float RowPitch => Grid.cellSize.y + Grid.spacing.y;

        /// <summary>Once, before the first draw.</summary>
        /// <param name="beside">The rect its rows' tooltips stand right of.</param>
        public void Attach(UiConfig config, Tooltip tooltip, RectTransform beside)
        {
            _config = config;
            _tooltip = tooltip;
            _beside = beside;
            Template.gameObject.SetActive(false);
            HideDropLine();
        }

        /// <summary>As <see cref="CharacterRowView.ShowInventoryHint"/>, for every row, those to come included.</summary>
        public void ShowInventoryHint(bool hasInventory)
        {
            if (hasInventory == _hasInventory)
            {
                return;
            }

            _hasInventory = hasInventory;
            foreach (var row in _rows)
            {
                row.ShowInventoryHint(hasInventory);
            }
        }

        /// <summary>Draws a character at an index; after the last one, <see cref="EndAt"/>.</summary>
        public void Show(int index, in RosterCharacter character, bool isChosen)
        {
            if (index == _rows.Count)
            {
                MakeRow();
            }

            _rows[index].Show(character, isChosen);
        }

        /// <summary>How many characters there are: hides the rows past them.</summary>
        public void EndAt(int count)
        {
            _shown = count;
            for (int i = count; i < _rows.Count; i++)
            {
                _rows[i].Hide();
            }
        }

        public void ScrollToTop()
        {
            Scroll.Rewind();
        }

        /// <summary>For a pooled window's next opening: no row drawn, at its top, no drop line.</summary>
        public void Forget()
        {
            foreach (var row in _rows)
            {
                row.Forget();
            }

            EndAt(0);
            ScrollToTop();
            HideDropLine();
        }

        public void OnDrop(PointerEventData pointer)
        {
            if (pointer.button == PointerEventData.InputButton.Left)
            {
                Dropped?.Invoke(IndexAt(pointer));
            }
        }

        /// <summary>Shows where a drag would land; nothing while the pointer is elsewhere.</summary>
        public void ShowDropLine(PointerEventData pointer)
        {
            bool isOver = RectTransformUtility.RectangleContainsScreenPoint(Scroll.viewport, pointer.position, pointer.enterEventCamera);
            if (isOver)
            {
                // Around the middle of the gap between two rows, and whole within the list.
                float y = Mathf.Floor((Grid.spacing.y + DropLine.rect.height) / 2f) - IndexAt(pointer) * RowPitch;
                DropLine.anchoredPosition = new Vector2(0f, Mathf.Clamp(y, DropLine.rect.height - Content.rect.height, 0f));
                DropLine.SetAsLastSibling();
            }

            DropLine.gameObject.SetActive(isOver);
        }

        public void HideDropLine()
        {
            DropLine.gameObject.SetActive(false);
        }

        /// <summary>The index a row let go at the pointer is inserted at: past a row's middle, after it.</summary>
        private int IndexAt(PointerEventData pointer)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(Content, pointer.position, pointer.enterEventCamera, out var point);
            return Mathf.Clamp(Mathf.RoundToInt((Content.rect.yMax - point.y) / RowPitch), 0, _shown);
        }

        private void MakeRow()
        {
            var row = Instantiate(Template, Content, false);
            row.Attach(_config, _tooltip, _beside);
            row.ShowInventoryHint(_hasInventory);
            row.Clicked = clicked => RowClicked?.Invoke(clicked);
            row.RightClicked = clicked => RowRightClicked?.Invoke(clicked);
            row.DragStarted = dragged => RowDragStarted?.Invoke(dragged);
            row.DragMoved = pointer => RowDragMoved?.Invoke(pointer);
            row.DragEnded = over => RowDragEnded?.Invoke(over);
            _rows.Add(row);
        }
    }
}
