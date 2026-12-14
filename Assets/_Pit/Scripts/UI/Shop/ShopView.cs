using System;
using System.Collections.Generic;
using System.Text;
using Pit.Presentation.Items;
using Pit.UI.Common;
using Pit.UI.Windowing;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Pit.UI.Shop
{
    /// <summary>
    /// The shop window's content, on its prefab (decision 18): the tabs Buy, Sell and Buyback over one panel holding, on Buy
    /// and Sell, the category filter row with the chosen category's name and the search field under it (decisions 20 and
    /// 24; the count "N/M" on the search's row on every tab), the tab's left grid, the arrow and the tab's list; under them
    /// the gold and the list's total, the
    /// window's line, and the buttons Into (Buy only), the confirm and Reset, at the same places on every tab. Both grids
    /// are virtualized <see cref="SlotGrid"/>s scrolled by whole rows, so the stash's 10 000 items and a list's
    /// ShopListCapacity lines cost what a screenful does (decisions 25 and 26). It writes a text only when its value changed,
    /// tells <see cref="ShopController"/> what the player did, and decides nothing.
    /// </summary>
    public sealed class ShopView : MonoBehaviour, IViewReset
    {
        private const string Title = "Shop";
        private const string IntoName = "Where a buy goes";
        private const string IntoDescription = "The stash, or the bag of the character selected in the village.";

        public WindowView Frame = null!;
        [Tooltip("On the title band: the title in full when it is cut.")]
        public FullNameTip TitleTip = null!;
        [Tooltip("Buy, Sell and Buyback, in ShopTab's order; no navigation, so a click leaves none selected.")]
        public ChoiceButton[] Tabs = Array.Empty<ChoiceButton>();
        public TMP_Text[] TabLabels = Array.Empty<TMP_Text>();
        [Tooltip("The Buy and Sell tabs' search, over the left grid under the filter row; each tab keeps its own text.")]
        public SearchField Search = null!;
        [Tooltip("The category filter's row, right under the tabs on Buy and Sell; no Graphic, so a click between two tabs reaches nothing.")]
        public RectTransform FilterRow = null!;
        [Tooltip("The filter's tabs, in ItemCategories.Row's order; no navigation.")]
        public ChoiceButton[] Filters = Array.Empty<ChoiceButton>();
        [Tooltip("Each tab's glyph, in the same order; tinted plain or chosen.")]
        public Image[] FilterGlyphs = Array.Empty<Image>();
        [Tooltip("Each tab's tooltip, its category's name, below the tab.")]
        public HoverTip[] FilterTips = Array.Empty<HoverTip>();
        [Tooltip("The categories' names, from the manifest's shop.filter.categories, in the same order.")]
        public string[] FilterNames = Array.Empty<string>();
        [Tooltip("The chosen category's name, right of the row (a child of it).")]
        public TMP_Text FilterLabel = null!;
        [Tooltip("The left grid; it scrolls by whole rows (its step is the slots' pitch).")]
        public PixelScroll Scroll = null!;
        [Tooltip("An inactive slot; the left grid makes its slots from it.")]
        public ItemSlotView SlotTemplate = null!;
        [Tooltip("From one slot to the next, right and down, on both grids.")]
        public float Pitch;
        [Tooltip("In the left grid while it shows nothing: why.")]
        public TMP_Text Empty = null!;
        [Tooltip("The list's slots' parent: its scroll's content.")]
        public RectTransform ListContent = null!;
        [Tooltip("The list; it scrolls by whole rows (its step is the slots' pitch).")]
        public PixelScroll ListScroll = null!;
        [Tooltip("An inactive slot; the list makes its slots from it.")]
        public ItemSlotView ListTemplate = null!;
        [Tooltip("Between the grids; decoration only.")]
        public Image Arrow = null!;
        [Tooltip("Over the list: its lines of its capacity, 'N/M'.")]
        public TMP_Text ListCount = null!;
        [Tooltip("The player's gold, under the left grid.")]
        public TMP_Text Gold = null!;
        [Tooltip("The list's total, under it.")]
        public TMP_Text Total = null!;
        [Tooltip("The window's line: the newest reason.")]
        public TMP_Text Message = null!;
        [Tooltip("The Buy tab's toggle between the stash and the selected character.")]
        public TextButton Into = null!;
        public HoverTip IntoTip = null!;
        [Tooltip("Buy, Sell or Buy back: sends the shown tab's whole list as one deal.")]
        public TextButton Confirm = null!;
        [Tooltip("On the confirm button: why it is off.")]
        public HoverTip ConfirmTip = null!;
        [Tooltip("Clears the shown tab's list.")]
        public TextButton Reset = null!;

        private readonly StringBuilder _text = new StringBuilder(16);
        private readonly TipForward _goodsTips = new TipForward();
        private readonly TipForward _listTips = new TipForward();
        private UiConfig _config = null!;
        private Tooltip _tooltip = null!;
        // What was written last; a reference compare for the strings, which are kept ones.
        private string _empty = "";
        private string _message = "";
        private string _confirmLabel = "";
        private string _whyNot = "";
        private string _intoLabel = "";
        private bool _isIntoUsable = true;
        private bool _mayReset = true;
        private bool _isConfirmUsable = true;
        private long _gold = -1;
        private long _total = -1;
        private bool _isTotalShort;
        private int _lines = -1;
        private int _capacity = -1;
        private IReadOnlyList<ItemCategory> _categories = Array.Empty<ItemCategory>();
        // The filter row as last drawn: shown or hidden, and the chosen tab; null and -1 for not drawn since the view was
        // made or forgotten.
        private bool? _wasFilterShown;
        private int _chosenFilter = -1;

        /// <summary>The tab's left grid: goods, stash items or sales.</summary>
        public SlotGrid Goods { get; private set; } = null!;

        /// <summary>The tab's list.</summary>
        public SlotGrid List { get; private set; } = null!;

        public ShopTab Tab { get; private set; }

        public Action<ShopTab>? TabClicked { get; set; }

        public Action? IntoClicked { get; set; }

        public Action? ConfirmClicked { get; set; }

        public Action? ResetClicked { get; set; }

        /// <summary>A left grid's view was clicked, without Shift for the right button.</summary>
        public Action<int, PointerEventData.InputButton>? GoodClicked { get; set; }

        public Action<int>? GoodShiftRightClicked { get; set; }

        /// <summary>A list's view was clicked, without Shift for the right button.</summary>
        public Action<int, PointerEventData.InputButton>? LineClicked { get; set; }

        public Action<int>? LineShiftRightClicked { get; set; }

        /// <summary>Whether Shift is held now, which turns a right click into a Shift+right click.</summary>
        public Func<bool>? IsShiftHeld { get; set; }

        /// <summary>A filter tab was clicked: its category.</summary>
        public Action<ItemCategory>? FilterClicked { get; set; }

        /// <summary>Once, when the view is made: the slots of both grids, the filter's tabs.</summary>
        public void Attach(UiConfig config, SlotLooks looks, Tooltip tooltip, ItemTooltip itemTooltip, ItemCategories categories)
        {
            _config = config;
            _tooltip = tooltip;
            _categories = categories.Row;
            Goods = new SlotGrid(Scroll.content, SlotTemplate, Pitch, Scroll);
            Goods.Attach(config.ShopGridColumns, config.ShopGridRows, (slot, view) =>
            {
                slot.Attach(config, looks, tooltip, itemTooltip, _goodsTips, view);
                slot.Slot.Clicked = button => GoodClicked?.Invoke(view, button);
                slot.Slot.ShiftRightClicked = () => GoodShiftRightClicked?.Invoke(view);
                slot.Slot.IsShiftHeld = ShiftHeld;
            });
            List = new SlotGrid(ListContent, ListTemplate, Pitch, ListScroll);
            List.Attach(config.ShopListColumns, config.ShopListRows, (slot, view) =>
            {
                slot.Attach(config, looks, tooltip, itemTooltip, _listTips, view);
                slot.Slot.Clicked = button => LineClicked?.Invoke(view, button);
                slot.Slot.ShiftRightClicked = () => LineShiftRightClicked?.Invoke(view);
                slot.Slot.IsShiftHeld = ShiftHeld;
            });
            TitleTip.Attach(tooltip);
            Frame.SetTitle(Title);
            Search.Attach(config);
            Into.Attach(config);
            Into.onClick.AddListener(() => IntoClicked?.Invoke());
            IntoTip.Attach(tooltip, IntoName, IntoDescription);
            Confirm.Attach(config);
            Confirm.onClick.AddListener(() => ConfirmClicked?.Invoke());
            ConfirmTip.Attach(tooltip, "", "");
            Reset.Attach(config);
            Reset.onClick.AddListener(() => ResetClicked?.Invoke());
            Empty.color = config.DisabledTextColor;
            Message.color = config.WarningColor;
            Gold.color = config.DigitColor;
            Total.color = config.DigitColor;
            ListCount.color = config.TextColor;
            for (int i = 0; i < Tabs.Length; i++)
            {
                var tab = (ShopTab)i;
                Tabs[i].onClick.AddListener(() => TabClicked?.Invoke(tab));
            }

            FilterLabel.color = config.TitleColor;
            for (int i = 0; i < Filters.Length; i++)
            {
                var category = _categories[i];
                Filters[i].onClick.AddListener(() => FilterClicked?.Invoke(category));
                FilterTips[i].Attach(tooltip, FilterNames[i], "", TipSide.Below, (RectTransform)Filters[i].transform);
                FilterGlyphs[i].color = config.TextColor;
            }

            Present(ShopTab.Buy);
        }

        /// <summary>Nothing of the last opening: on Buy, no slot drawn, the search empty, the grids at their top, every text written anew.</summary>
        public void Forget()
        {
            TabClicked = null;
            IntoClicked = null;
            ConfirmClicked = null;
            ResetClicked = null;
            GoodClicked = null;
            GoodShiftRightClicked = null;
            LineClicked = null;
            LineShiftRightClicked = null;
            IsShiftHeld = null;
            FilterClicked = null;
            _wasFilterShown = null;
            _chosenFilter = -1;
            ShowTips(null, null);
            Goods.Forget();
            List.Forget();
            Search.Forget();
            _empty = "";
            Empty.gameObject.SetActive(false);
            DrawMessage("");
            _intoLabel = "";
            _isIntoUsable = true;
            Into.interactable = true;
            IntoTip.Say(IntoName, IntoDescription);
            _confirmLabel = "";
            _whyNot = "";
            _isConfirmUsable = true;
            Confirm.interactable = true;
            _mayReset = true;
            Reset.interactable = true;
            _gold = -1;
            _total = -1;
            _isTotalShort = false;
            Total.color = _config.DigitColor;
            _lines = -1;
            _capacity = -1;
            Present(ShopTab.Buy);
        }

        /// <summary>Shows a tab, its grids from the top, drawn at the next draw.</summary>
        public void ShowTab(ShopTab tab)
        {
            if (tab != Tab)
            {
                Present(tab);
            }
        }

        /// <summary>Whose tooltip lines the grids' slots show: the shown tab's page's.</summary>
        public void ShowTips(IItemTipLines? goods, IItemTipLines? list)
        {
            _goodsTips.Target = goods;
            _listTips.Target = list;
        }

        /// <summary>The list's slots: its lines from the first slot, then empty slots up to its places' end (decision 26).</summary>
        public void DrawList(ShopList list, ItemPlace place)
        {
            if (!List.Place(ListPlaces(list), list.Version))
            {
                return;
            }

            for (int i = 0; i < List.ViewCount; i++)
            {
                int line = List.PlaceOf(i);
                if (line < 0)
                {
                    continue;
                }

                if (line < list.Lines.Count)
                {
                    var listed = list.Lines[line];
                    var seen = listed.Seen;
                    List.ViewAt(i).Show(new SlotItem(seen.Id, listed.Count, seen.Instance, seen.Level, false), place, false);
                }
                else
                {
                    List.ViewAt(i).Show(default, place, false);
                }
            }
        }

        /// <summary>Scrolls the list by the fewest whole rows that show a line (decision 27).</summary>
        public void ShowLine(ShopList list, int line)
        {
            List.Reveal(line, ListPlaces(list));
        }

        /// <summary>In the left grid while it shows nothing: why; empty hides it.</summary>
        public void DrawEmpty(string text)
        {
            if (ReferenceEquals(text, _empty))
            {
                return;
            }

            _empty = text;
            Empty.gameObject.SetActive(text.Length > 0);
            Empty.SetText(text);
        }

        /// <summary>The list's lines of its capacity, in the warning color while full (never at capacity 0: nothing to warn of).</summary>
        public void DrawCount(int lines, int capacity)
        {
            if (lines == _lines && capacity == _capacity)
            {
                return;
            }

            _lines = lines;
            _capacity = capacity;
            ListCount.SetText("{0}/{1}", (float)lines, (float)capacity);
            ListCount.color = capacity > 0 && lines >= capacity ? _config.WarningColor : _config.TextColor;
        }

        /// <summary>The gold, as the top bar writes it.</summary>
        public void DrawGold(long gold)
        {
            if (gold == _gold)
            {
                return;
            }

            _gold = gold;
            Gold.SetText(default(NumberText).AppendAmount(_text.Clear(), gold));
        }

        /// <summary>The list's total, in the warning color while above the gold (a Buy or a Buyback).</summary>
        public void DrawTotal(long total, bool isShort)
        {
            if (total != _total)
            {
                _total = total;
                Total.SetText(default(NumberText).AppendAmount(_text.Clear(), total));
            }

            if (isShort != _isTotalShort)
            {
                _isTotalShort = isShort;
                Total.color = isShort ? _config.WarningColor : _config.DigitColor;
            }
        }

        /// <summary>The confirm button: its label, and whether it can be clicked, the tooltip saying why not.</summary>
        public void DrawConfirm(string label, string whyNot)
        {
            if (!ReferenceEquals(label, _confirmLabel))
            {
                _confirmLabel = label;
                Confirm.Label.SetText(label);
            }

            bool isUsable = whyNot.Length == 0;
            if (isUsable != _isConfirmUsable)
            {
                _isConfirmUsable = isUsable;
                Confirm.interactable = isUsable;
            }

            if (!ReferenceEquals(whyNot, _whyNot))
            {
                _whyNot = whyNot;
                ConfirmTip.Say(whyNot, "");
            }
        }

        public void DrawReset(bool mayReset)
        {
            if (mayReset != _mayReset)
            {
                _mayReset = mayReset;
                Reset.interactable = mayReset;
            }
        }

        /// <summary>The Into toggle: its text, and whether it can be clicked, with the tooltip saying why not.</summary>
        public void DrawInto(string label, bool isUsable, string whyNot)
        {
            if (!ReferenceEquals(label, _intoLabel))
            {
                _intoLabel = label;
                Into.Label.SetText(label);
            }

            if (isUsable != _isIntoUsable)
            {
                _isIntoUsable = isUsable;
                Into.interactable = isUsable;
                IntoTip.Say(isUsable ? IntoName : whyNot, isUsable ? IntoDescription : "");
            }
        }

        /// <summary>
        /// The filter row: shown on a tab with a filter; the chosen tab's look, each glyph's plain or chosen tint and the
        /// label's name, each written only when it changed.
        /// </summary>
        public void DrawFilter(bool isShown, ItemCategory chosen)
        {
            if (isShown != _wasFilterShown)
            {
                _wasFilterShown = isShown;
                FilterRow.gameObject.SetActive(isShown);
            }

            int index = IndexOf(chosen);
            if (!isShown || index == _chosenFilter)
            {
                return;
            }

            _chosenFilter = index;
            for (int i = 0; i < Filters.Length; i++)
            {
                bool isChosen = i == index;
                Filters[i].Choose(isChosen);
                var tint = isChosen ? _config.DigitColor : _config.TextColor;
                if (FilterGlyphs[i].color != tint)
                {
                    FilterGlyphs[i].color = tint;
                }
            }

            FilterLabel.SetText(index >= 0 ? FilterNames[index] : "");
        }

        /// <summary>The window's line; empty for none.</summary>
        public void DrawMessage(string message)
        {
            if (string.Equals(message, _message, StringComparison.Ordinal))
            {
                return;
            }

            _message = message;
            Message.SetText(message);
        }

        /// <summary>
        /// Decision 26: the list's lines, then empty slots to the end of the row holding the next line's place, at least the
        /// slots shown at once, at most its capacity; so the bar scrolls only over lines and the room for one more.
        /// </summary>
        private int ListPlaces(ShopList list)
        {
            int columns = _config.ShopListColumns;
            int room = (list.Lines.Count + columns) / columns * columns;
            return Math.Min(list.Capacity, Math.Max(List.ViewCount, room));
        }

        private int IndexOf(ItemCategory category)
        {
            for (int i = 0; i < _categories.Count; i++)
            {
                if (_categories[i] == category)
                {
                    return i;
                }
            }

            return -1;
        }

        private bool ShiftHeld()
        {
            return IsShiftHeld != null && IsShiftHeld();
        }

        private void Present(ShopTab tab)
        {
            Tab = tab;
            Into.gameObject.SetActive(tab == ShopTab.Buy);
            Search.gameObject.SetActive(tab != ShopTab.Buyback);
            for (int i = 0; i < Tabs.Length; i++)
            {
                bool isChosen = i == (int)tab;
                Tabs[i].Choose(isChosen);
                TabLabels[i].color = isChosen ? _config.TitleColor : _config.TextColor;
                // The chosen tab joins the panel under it; the others stand on its edge, higher.
                var rect = (RectTransform)Tabs[i].transform;
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, isChosen ? 0f : _config.TabLift);
            }

            Goods.Rewind();
            List.Rewind();
            // The tooltip may be gone before this, with the scene.
            if (_tooltip != null && _tooltip.Hovered != null && (_tooltip.Hovered.IsChildOf(Scroll.transform) || _tooltip.Hovered.IsChildOf(ListScroll.transform)))
            {
                _tooltip.Hide();
            }
        }

        /// <summary>The slots' lines, made once with the view, forwarded to the shown page's.</summary>
        private sealed class TipForward : IItemTipLines
        {
            public IItemTipLines? Target { get; set; }

            public void Write(int view, StringBuilder text)
            {
                Target?.Write(view, text);
            }
        }
    }
}
