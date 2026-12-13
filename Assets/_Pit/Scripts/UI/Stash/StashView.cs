using System;
using System.Collections.Generic;
using Pit.Presentation;
using Pit.Presentation.Items;
using Pit.UI.Common;
using Pit.UI.Windowing;
using TMPro;
using UnityEngine;

namespace Pit.UI.Stash
{
    /// <summary>
    /// The stash window's content, on its prefab: the sort buttons, the search field, the grid of the stash's items in the
    /// window's order and the line under it. The grid is a virtualized <see cref="SlotGrid"/>: only the shown rows' slots
    /// exist (UiConfig StashColumns × StashRows, made once), moved and drawn again when it scrolls by a row or the order
    /// changes, so a big stash costs what a small one does. It tells <see cref="StashController"/> what the player did; it decides nothing.
    /// </summary>
    public sealed class StashView : MonoBehaviour, IViewReset
    {
        public WindowView Frame = null!;
        [Tooltip("On the title band: the title in full when it is cut.")]
        public FullNameTip TitleTip = null!;
        [Tooltip("Kind, Rank, Rarity and Name, in StashSort's order; no navigation, so a click leaves none selected.")]
        public ChoiceButton[] SortButtons = Array.Empty<ChoiceButton>();
        public TMP_Text[] SortLabels = Array.Empty<TMP_Text>();
        [Tooltip("On each sort button: what its order is.")]
        public HoverTip[] SortTips = Array.Empty<HoverTip>();
        public SearchField Search = null!;
        [Tooltip("The grid; it scrolls by whole rows (its step is the slots' pitch).")]
        public PixelScroll Scroll = null!;
        [Tooltip("The grid around its slots: an item dropped there goes to the stash.")]
        public DropArea GridArea = null!;
        [Tooltip("An inactive slot; the grid makes its slots from it.")]
        public ItemSlotView SlotTemplate = null!;
        [Tooltip("From one slot to the next, right and down.")]
        public float Pitch;
        [Tooltip("'The stash is empty.' or 'Nothing found.'")]
        public TMP_Text Empty = null!;
        [Tooltip("Under the grid: how many items are shown.")]
        public TMP_Text Count = null!;
        [Tooltip("The window's line, right of the count.")]
        public TMP_Text Message = null!;

        // The stash slot each slot view shows; -1 for none.
        private int[] _shown = Array.Empty<int>();
        private UiConfig _config = null!;
        private SlotGrid _grid = null!;
        // What was drawn last.
        private int _drawnCount = -1;
        private int _drawnTotal = -1;
        private bool _drawnSearching;

        /// <summary>The grid's slots, as many as it shows at once.</summary>
        public IReadOnlyList<ItemSlotView> Slots => _grid.Views;

        /// <summary>The first row shown.</summary>
        public int FirstRow => _grid.FirstRow;

        public Action<StashSort>? SortClicked { get; set; }

        /// <summary>Once, when the view is made: the slots of the rows it shows.</summary>
        public void Attach(UiConfig config, SlotLooks looks, Tooltip tooltip, ItemTooltip itemTooltip)
        {
            _config = config;
            _grid = new SlotGrid(Scroll.content, SlotTemplate, Pitch, Scroll);
            _grid.Attach(config.StashColumns, config.StashRows, (slot, _) => slot.Attach(config, looks, tooltip, itemTooltip, ItemPlace.Stash));
            _shown = new int[_grid.ViewCount];
            Array.Fill(_shown, -1);

            TitleTip.Attach(tooltip);
            Frame.SetTitle(VillageLines.Stash);
            Search.Attach(config);
            Message.color = config.WarningColor;
            Count.color = config.TextColor;
            Empty.color = config.DisabledTextColor;
            for (int i = 0; i < SortButtons.Length; i++)
            {
                var sort = (StashSort)i;
                SortLabels[i].SetText(sort.ToString());
                SortTips[i].Attach(tooltip, $"Sort by {Words(sort)}, then {ThenWords(sort)}", "");
                SortButtons[i].onClick.AddListener(() => SortClicked?.Invoke(sort));
            }

            ShowSort(StashSort.Kind);
        }

        /// <summary>Nothing of the last opening: no slot drawn or lit, the search empty, the sort by kind, the grid at its top.</summary>
        public void Forget()
        {
            SortClicked = null;
            GridArea.Dropped = null;
            _drawnCount = -1;
            _drawnTotal = -1;
            _drawnSearching = false;
            _grid.Forget();
            Array.Fill(_shown, -1);
            Search.Forget();
            Message.SetText("");
            ShowSort(StashSort.Kind);
        }

        /// <summary>The stash slot a slot view shows; -1 for none.</summary>
        public int SlotOf(int view)
        {
            return _shown[view];
        }

        /// <summary>Shows a sort as the chosen one.</summary>
        public void ShowSort(StashSort sort)
        {
            for (int i = 0; i < SortButtons.Length; i++)
            {
                bool isChosen = i == (int)sort;
                SortButtons[i].Choose(isChosen);
                SortLabels[i].color = isChosen ? _config.TitleColor : _config.TextColor;
                var rect = (RectTransform)SortButtons[i].transform;
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, isChosen ? 0f : _config.TabLift);
            }
        }

        /// <summary>The window's line; empty for none.</summary>
        public void ShowMessage(string message)
        {
            Message.SetText(message);
        }

        /// <summary>Draws what changed since the last draw: the order, the stash's items, the rows scrolled to.</summary>
        public void Draw(StashOrder order, ObservableData<StashSnapshot> data)
        {
            // Both versions only grow, so their sum changes when either did.
            if (_grid.Place(order.Count, order.Version + data.Version))
            {
                DrawSlots(order, data.Value);
            }

            DrawCount(order);
        }

        private void DrawSlots(StashOrder order, StashSnapshot stash)
        {
            for (int i = 0; i < _grid.ViewCount; i++)
            {
                int place = _grid.PlaceOf(i);
                if (place < 0)
                {
                    _shown[i] = -1;
                    continue;
                }

                int index = order.IndexAt(place);
                _shown[i] = stash.Slots[index];
                _grid.ViewAt(i).Show(stash.Items[index]);
            }
        }

        private void DrawCount(StashOrder order)
        {
            if (order.Count == _drawnCount && order.Total == _drawnTotal && order.IsSearching == _drawnSearching)
            {
                return;
            }

            _drawnCount = order.Count;
            _drawnTotal = order.Total;
            _drawnSearching = order.IsSearching;
            if (order.IsSearching)
            {
                Count.SetText("{0} of {1}", (float)order.Count, (float)order.Total);
            }
            else if (order.Total == 1)
            {
                Count.SetText("1 item");
            }
            else
            {
                Count.SetText("{0} items", (float)order.Total);
            }

            bool isEmpty = order.Count == 0;
            Empty.gameObject.SetActive(isEmpty);
            if (isEmpty)
            {
                Empty.SetText(order.Total == 0 ? "The stash is empty." : "Nothing found.");
            }
        }

        private string Words(StashSort sort)
        {
            return sort.ToString().ToLowerInvariant();
        }

        /// <summary>The other orders, as ties go by them.</summary>
        private string ThenWords(StashSort sort)
        {
            var others = new List<string>();
            for (var field = StashSort.Kind; field <= StashSort.Name; field++)
            {
                if (field != sort)
                {
                    others.Add(Words(field));
                }
            }

            return $"{others[0]}, {others[1]} and {others[2]}";
        }
    }
}
