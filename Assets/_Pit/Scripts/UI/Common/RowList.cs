using System;
using System.Collections.Generic;
using Pit.Sim.Content;
using Pit.UI.Windowing;
using UnityEngine;

namespace Pit.UI.Common
{
    /// <summary>
    /// A list of pooled rows, one pitch apart down its scroll's content (the quests' and the forge's recipes): only the rows
    /// shown at once exist, made once, moved and drawn again when the list scrolls by a row or what it shows changed, and a
    /// scrolled list never shows an empty row under its last. A plain class a view makes in its Attach from its own
    /// serialized fields, as <see cref="SlotGrid"/>; it says which place each row shows, its owner draws them.
    /// </summary>
    public sealed class RowList<TRow> where TRow : MonoBehaviour, IViewReset
    {
        private readonly PixelScroll _scroll;
        private readonly TRow _template;
        private readonly float _pitch;
        private readonly List<TRow> _rows = new List<TRow>();
        // The place each row shows; -1 for none.
        private int[] _places = Array.Empty<int>();
        // What was placed last; -1 for nothing yet.
        private int _count = -1;
        private uint _version;
        private int _firstRow = -1;
        private ContentId _chosen;

        public RowList(PixelScroll scroll, TRow template, float pitch)
        {
            _scroll = scroll;
            _template = template;
            _pitch = pitch;
        }

        public IReadOnlyList<TRow> Rows => _rows;

        /// <summary>Once: the rows shown at once, made from the inactive template beside it, each attached by its owner.</summary>
        public void Attach(int rows, Action<TRow> attachRow)
        {
            _template.gameObject.SetActive(false);
            _places = new int[rows];
            for (int i = 0; i < rows; i++)
            {
                var row = UnityEngine.Object.Instantiate(_template, _template.transform.parent, false);
                row.name = $"Row{i}";
                attachRow(row);
                row.gameObject.SetActive(false);
                _rows.Add(row);
                _places[i] = -1;
            }
        }

        /// <summary>The place a row shows; -1 for none.</summary>
        public int PlaceOf(int row)
        {
            return _places[row];
        }

        /// <summary>
        /// The content's height by whole rows for a count of places, the first row from the scroll (back to the last full
        /// screen when the count shrank under it), each shown row moved to its place and the rest hidden; returns whether
        /// the shown rows are to be drawn: the count, the version, the first row or the chosen one changed.
        /// </summary>
        public bool Place(int count, uint version, ContentId chosen)
        {
            Size(count);
            var content = _scroll.content;
            int lastFirst = Math.Max(count - _rows.Count, 0);
            int firstRow = Mathf.RoundToInt(content.anchoredPosition.y / _pitch);
            if (firstRow > lastFirst || firstRow < 0)
            {
                firstRow = Math.Clamp(firstRow, 0, lastFirst);
                _scroll.StopMovement();
                content.anchoredPosition = new Vector2(content.anchoredPosition.x, firstRow * _pitch);
            }

            if (count == _count && version == _version && firstRow == _firstRow && chosen == _chosen)
            {
                return false;
            }

            _count = count;
            _version = version;
            _firstRow = firstRow;
            _chosen = chosen;
            for (int i = 0; i < _rows.Count; i++)
            {
                int place = firstRow + i;
                var row = _rows[i];
                if (place >= count)
                {
                    _places[i] = -1;
                    if (row.gameObject.activeSelf)
                    {
                        row.gameObject.SetActive(false);
                    }

                    continue;
                }

                _places[i] = place;
                var rect = (RectTransform)row.transform;
                var position = new Vector2(rect.anchoredPosition.x, -place * _pitch);
                if (rect.anchoredPosition != position)
                {
                    rect.anchoredPosition = position;
                }

                if (!row.gameObject.activeSelf)
                {
                    row.gameObject.SetActive(true);
                }
            }

            return true;
        }

        /// <summary>
        /// The content's height for a count of places, then the list scrolled by the fewest whole rows that bring a place into
        /// the shown ones; one that is shown leaves it still. Placed again at the next place.
        /// </summary>
        public void Reveal(int place, int count)
        {
            Size(count);
            var content = _scroll.content;
            int scrolled = Mathf.RoundToInt(content.anchoredPosition.y / _pitch);
            int firstRow = Math.Clamp(scrolled, Math.Max(place - _rows.Count + 1, 0), place);
            if (firstRow != scrolled)
            {
                _scroll.StopMovement();
                content.anchoredPosition = new Vector2(content.anchoredPosition.x, firstRow * _pitch);
            }
        }

        /// <summary>Back to its top; placed again at the next place.</summary>
        public void Rewind()
        {
            _scroll.Rewind();
            _count = -1;
            _firstRow = -1;
        }

        /// <summary>For a pooled window's next opening: no row drawn, none shown, the list at its top.</summary>
        public void Forget()
        {
            for (int i = 0; i < _rows.Count; i++)
            {
                _rows[i].Forget();
                _rows[i].gameObject.SetActive(false);
                _places[i] = -1;
            }

            _count = -1;
            _version = 0;
            _firstRow = -1;
            _chosen = default;
            _scroll.Rewind();
        }

        private void Size(int count)
        {
            var content = _scroll.content;
            if (!Mathf.Approximately(content.sizeDelta.y, count * _pitch))
            {
                content.sizeDelta = new Vector2(content.sizeDelta.x, count * _pitch);
            }
        }
    }
}
