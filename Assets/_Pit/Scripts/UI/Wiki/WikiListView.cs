using System;
using System.Collections.Generic;
using Pit.Sim.Content;
using Pit.UI.Common;
using Pit.UI.Windowing;
using TMPro;
using UnityEngine;

namespace Pit.UI.Wiki
{
    /// <summary>A tab's left side: its search and its list, virtualized (only the rows shown at once have views) and scrolled by whole rows.</summary>
    public sealed class WikiListView : MonoBehaviour, IViewReset
    {
        public SearchField Search = null!;
        [Tooltip("The list; it scrolls by whole rows (its step is the rows' pitch).")]
        public PixelScroll Scroll = null!;
        [Tooltip("An inactive row in the list's content; the list makes its rows from it.")]
        public WikiRowView RowTemplate = null!;
        [Tooltip("From one row to the next, down.")]
        public float Pitch;
        [Tooltip("In the list while it has no row.")]
        public TMP_Text Empty = null!;

        private RowList<WikiRowView> _list = null!;

        /// <summary>The row views, made once; those past the entries are hidden.</summary>
        public IReadOnlyList<WikiRowView> Rows => _list.Rows;

        public Action<ContentId>? RowClicked { get; set; }

        /// <summary>Once, when the view is made.</summary>
        /// <param name="rows">How many are shown at once.</param>
        public void Attach(UiConfig config, SlotLooks looks, Tooltip tooltip, ItemTooltip itemTooltip, int rows)
        {
            Search.Attach(config);
            Empty.color = config.DisabledTextColor;
            Empty.gameObject.SetActive(false);
            _list = new RowList<WikiRowView>(Scroll, RowTemplate, Pitch);
            _list.Attach(rows, row =>
            {
                row.Attach(config, looks, tooltip, itemTooltip);
                row.Button.onClick.AddListener(() => RowClicked?.Invoke(row.Entry));
            });
        }

        /// <param name="version">Another one when the entries changed.</param>
        public void Draw(IReadOnlyList<WikiEntry> entries, ContentId chosen, uint version)
        {
            bool isEmpty = entries.Count == 0;
            if (isEmpty != Empty.gameObject.activeSelf)
            {
                Empty.gameObject.SetActive(isEmpty);
            }

            if (!_list.Place(entries.Count, version, chosen))
            {
                return;
            }

            for (int i = 0; i < _list.Rows.Count; i++)
            {
                int place = _list.PlaceOf(i);
                if (place >= 0)
                {
                    var entry = entries[place];
                    _list.Rows[i].Show(entry, entry.IsOpen && entry.Id == chosen);
                }
            }
        }

        /// <summary>Scrolled by the fewest whole rows that show this place of so many; drawn at the next <see cref="Draw"/>.</summary>
        public void Reveal(int place, int count)
        {
            _list.Reveal(place, count);
        }

        /// <summary>Back to its top.</summary>
        public void Rewind()
        {
            _list.Rewind();
        }

        public void Forget()
        {
            RowClicked = null;
            Search.Forget();
            Empty.gameObject.SetActive(false);
            _list.Forget();
        }
    }
}
