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
    /// window's order and the line under it. The grid is virtualized: only the shown rows' slots exist (UiConfig
    /// StashColumns × StashRows, made once), moved and drawn again when it scrolls by a row or the order changes, so a big
    /// stash costs what a small one does. It tells <see cref="StashController"/> what the player did; it decides nothing.
    /// </summary>
    public sealed class StashView : MonoBehaviour, IViewReset
    {
        private const string Title = "Stash";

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

        private readonly List<ItemSlotView> _slots = new List<ItemSlotView>();
        // The stash slot each slot view shows; -1 for none.
        private int[] _shown = Array.Empty<int>();
        private UiConfig _config = null!;
        private int _columns;
        // What was drawn last.
        private uint _orderVersion;
        private uint _snapshotVersion;
        private int _firstRow = -1;
        private int _drawnCount = -1;
        private int _drawnTotal = -1;
        private bool _drawnSearching;
        private int _rows = -1;

        /// <summary>The grid's slots, as many as it shows at once.</summary>
        public IReadOnlyList<ItemSlotView> Slots => _slots;

        /// <summary>The first row shown.</summary>
        public int FirstRow => Math.Max(_firstRow, 0);

        public Action<StashSort>? SortClicked { get; set; }

        /// <summary>Once, when the view is made: the slots of the rows it shows.</summary>
        public void Attach(UiConfig config, SlotLooks looks, Tooltip tooltip, ItemTooltip itemTooltip)
        {
            _config = config;
            _columns = config.StashColumns;
            SlotTemplate.gameObject.SetActive(false);
            int count = config.StashColumns * config.StashRows;
            _shown = new int[count];
            for (int i = 0; i < count; i++)
            {
                var slot = Instantiate(SlotTemplate, SlotTemplate.transform.parent, false);
                slot.name = $"Slot{i}";
                slot.Attach(config, looks, tooltip, itemTooltip, ItemPlace.Stash);
                _slots.Add(slot);
                _shown[i] = -1;
            }

            TitleTip.Attach(tooltip);
            Frame.SetTitle(Title);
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
            _orderVersion = 0;
            _snapshotVersion = 0;
            _firstRow = -1;
            _drawnCount = -1;
            _drawnTotal = -1;
            _drawnSearching = false;
            _rows = -1;
            for (int i = 0; i < _slots.Count; i++)
            {
                _slots[i].Forget();
                _slots[i].gameObject.SetActive(false);
                _shown[i] = -1;
            }

            Search.Forget();
            Scroll.Rewind();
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
            int rows = (order.Count + _columns - 1) / _columns;
            if (rows != _rows)
            {
                _rows = rows;
                var content = Scroll.content;
                content.sizeDelta = new Vector2(content.sizeDelta.x, rows * Pitch);
            }

            int firstRow = Mathf.Clamp(Mathf.RoundToInt(Scroll.content.anchoredPosition.y / Pitch), 0, Math.Max(rows - 1, 0));
            if (order.Version != _orderVersion || data.Version != _snapshotVersion || firstRow != _firstRow)
            {
                _orderVersion = order.Version;
                _snapshotVersion = data.Version;
                _firstRow = firstRow;
                DrawSlots(order, data.Value);
            }

            DrawCount(order);
        }

        private void DrawSlots(StashOrder order, StashSnapshot stash)
        {
            for (int i = 0; i < _slots.Count; i++)
            {
                int place = _firstRow * _columns + i;
                var slot = _slots[i];
                if (place >= order.Count)
                {
                    _shown[i] = -1;
                    if (slot.gameObject.activeSelf)
                    {
                        slot.gameObject.SetActive(false);
                    }

                    continue;
                }

                int index = order.IndexAt(place);
                _shown[i] = stash.Slots[index];
                var rect = slot.Rect;
                var position = new Vector2(i % _columns * Pitch, -(_firstRow + i / _columns) * Pitch);
                if (rect.anchoredPosition != position)
                {
                    rect.anchoredPosition = position;
                }

                if (!slot.gameObject.activeSelf)
                {
                    slot.gameObject.SetActive(true);
                }

                slot.Show(stash.Items[index]);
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
