using System;
using System.Collections.Generic;
using UnityEngine;

namespace Pit.UI.Common
{
    /// <summary>
    /// A grid of pooled item slots, columns a row, every pitch from its content's top left: only the slots of the rows shown
    /// at once exist, made once, moved and drawn again when the grid scrolls by a row or what it shows changed, so a full
    /// stash costs what a screenful does. A plain class a view makes in its Attach from its own serialized fields; without a
    /// scroll it is never scrolled and shows its first rows. A scrolled one never shows an empty row under its last (decision
    /// 27 of M4e) and can bring a place into view. It says which place each slot shows; its owner draws them.
    /// </summary>
    public sealed class SlotGrid
    {
        private readonly RectTransform _content;
        private readonly ItemSlotView _template;
        private readonly float _pitch;
        private readonly PixelScroll? _scroll;
        private readonly List<ItemSlotView> _views = new List<ItemSlotView>();
        // The place each view shows; -1 for none.
        private int[] _places = Array.Empty<int>();
        private int _columns;
        // What was placed last; -1 for nothing yet.
        private int _count = -1;
        private uint _version;
        private int _firstRow = -1;

        public SlotGrid(RectTransform content, ItemSlotView template, float pitch, PixelScroll? scroll)
        {
            _content = content;
            _template = template;
            _pitch = pitch;
            _scroll = scroll;
        }

        /// <summary>The first row shown.</summary>
        public int FirstRow => Math.Max(_firstRow, 0);

        public int ViewCount => _views.Count;

        public IReadOnlyList<ItemSlotView> Views => _views;

        /// <summary>Once: the slots of the rows shown at once, each attached by its owner with its view index.</summary>
        public void Attach(int columns, int rows, Action<ItemSlotView, int> attachSlot)
        {
            _columns = columns;
            _template.gameObject.SetActive(false);
            int count = columns * rows;
            _places = new int[count];
            for (int i = 0; i < count; i++)
            {
                var view = UnityEngine.Object.Instantiate(_template, _template.transform.parent, false);
                view.name = $"Slot{i}";
                attachSlot(view, i);
                _views.Add(view);
                _places[i] = -1;
            }
        }

        /// <summary>The place a view shows; -1 for none.</summary>
        public int PlaceOf(int view)
        {
            return _places[view];
        }

        public ItemSlotView ViewAt(int view)
        {
            return _views[view];
        }

        /// <summary>
        /// The content's height by whole rows for a count of places, each shown view moved to its place and the rest hidden;
        /// returns whether the shown views are to be drawn: the count, the version or the first row changed. A caller folds
        /// what its places show into the one version (a sum of only-growing versions changes when any of them grew).
        /// </summary>
        public bool Place(int count, uint version)
        {
            int rows = Size(count);
            int firstRow = 0;
            if (_scroll != null)
            {
                // Past the last full screen (the count shrank while scrolled): back to it, no empty gap under the last row.
                int lastFirst = Math.Max(rows - _views.Count / _columns, 0);
                firstRow = ScrolledRow;
                if (firstRow > lastFirst)
                {
                    firstRow = lastFirst;
                    _scroll.StopMovement();
                    _content.anchoredPosition = new Vector2(_content.anchoredPosition.x, lastFirst * _pitch);
                }

                firstRow = Math.Max(firstRow, 0);
            }

            if (count == _count && version == _version && firstRow == _firstRow)
            {
                return false;
            }

            _count = count;
            _version = version;
            _firstRow = firstRow;
            for (int i = 0; i < _views.Count; i++)
            {
                int place = firstRow * _columns + i;
                var view = _views[i];
                if (place >= count)
                {
                    _places[i] = -1;
                    if (view.gameObject.activeSelf)
                    {
                        view.gameObject.SetActive(false);
                    }

                    continue;
                }

                _places[i] = place;
                var rect = view.Rect;
                var position = new Vector2(i % _columns * _pitch, -(firstRow + i / _columns) * _pitch);
                if (rect.anchoredPosition != position)
                {
                    rect.anchoredPosition = position;
                }

                if (!view.gameObject.activeSelf)
                {
                    view.gameObject.SetActive(true);
                }
            }

            return true;
        }

        /// <summary>
        /// With a scroll: the content's height for a count of places, then the content moved by the fewest whole rows that
        /// bring the place's row into the shown rows, the scroll's movement stopped; drawn at the next place. Without one, nothing.
        /// </summary>
        public void Reveal(int place, int count)
        {
            if (_scroll == null)
            {
                return;
            }

            Size(count);
            int shownRows = _views.Count / _columns;
            int row = place / _columns;
            int firstRow = Math.Max(ScrolledRow, 0);
            if (row < firstRow)
            {
                firstRow = row;
            }
            else if (row >= firstRow + shownRows)
            {
                firstRow = row - shownRows + 1;
            }
            else
            {
                return;
            }

            _scroll.StopMovement();
            _content.anchoredPosition = new Vector2(_content.anchoredPosition.x, firstRow * _pitch);
        }

        /// <summary>The row at the viewport's top, as the content's scroll stands now.</summary>
        private int ScrolledRow => Mathf.RoundToInt(_content.anchoredPosition.y / _pitch);

        /// <summary>A scrolled content's height by whole rows for a count of places, set when it changed; returns the rows.</summary>
        private int Size(int count)
        {
            int rows = (count + _columns - 1) / _columns;
            if (_scroll != null && !Mathf.Approximately(_content.sizeDelta.y, rows * _pitch))
            {
                _content.sizeDelta = new Vector2(_content.sizeDelta.x, rows * _pitch);
            }

            return rows;
        }

        /// <summary>Back to its top; drawn again at the next place.</summary>
        public void Rewind()
        {
            if (_scroll != null)
            {
                _scroll.Rewind();
            }

            _count = -1;
        }

        /// <summary>For a pooled window's next opening: no view drawn, none shown, the grid at its top.</summary>
        public void Forget()
        {
            for (int i = 0; i < _views.Count; i++)
            {
                _views[i].Forget();
                _views[i].gameObject.SetActive(false);
                _places[i] = -1;
            }

            _count = -1;
            _version = 0;
            _firstRow = -1;
            if (_scroll != null)
            {
                _scroll.Rewind();
            }
        }
    }
}
