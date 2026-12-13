using System;
using System.Collections.Generic;
using Pit.Presentation;
using Pit.Presentation.Items;
using Pit.UI.Common;
using Pit.UI.Windowing;
using TMPro;
using UnityEngine;

namespace Pit.UI.Shop
{
    /// <summary>
    /// The shop window's content, on its prefab: the tabs Buy, Sell and Buyback, the Buy tab's Into toggle (the Sell tab's
    /// search in its place) and one list of rows for every tab. The list is virtualized: only the rows it shows at once
    /// exist, moved and drawn again when it scrolls by a row or what it shows changed, so the stash's 10 000 items cost
    /// what ten do. It prices the shown rows with the snapshot's rules and turns off a Sell the shop refuses (a locked or
    /// unsellable item), as the rules say, only for the rows it draws; it tells <see cref="ShopController"/> what the player
    /// did, and sends nothing itself.
    /// </summary>
    public sealed class ShopView : MonoBehaviour, IViewReset
    {
        private const string Title = "Shop";
        private const string BuyLabel = "Buy";
        private const string SellLabel = "Sell";
        private const string BuybackLabel = "Buy back";
        private const string IntoName = "Where a buy goes";
        private const string IntoDescription = "The stash, or the bag of the character selected in the village.";
        private const string Other = "Other";

        public WindowView Frame = null!;
        [Tooltip("On the title band: the title in full when it is cut.")]
        public FullNameTip TitleTip = null!;
        [Tooltip("Buy, Sell and Buyback, in ShopTab's order; no navigation, so a click leaves none selected.")]
        public ChoiceButton[] Tabs = Array.Empty<ChoiceButton>();
        public TMP_Text[] TabLabels = Array.Empty<TMP_Text>();
        [Tooltip("The Buy tab's toggle between the stash and the selected character.")]
        public TextButton Into = null!;
        public HoverTip IntoTip = null!;
        [Tooltip("The Sell tab's search, in the toggle's place.")]
        public SearchField Search = null!;
        [Tooltip("The list; it scrolls by whole rows (its step is the rows' pitch).")]
        public PixelScroll Scroll = null!;
        [Tooltip("An inactive row; the list makes its rows from it.")]
        public ShopRowView RowTemplate = null!;
        [Tooltip("From one row to the next, down.")]
        public float Pitch;
        [Tooltip("'Nothing sold yet.', 'The stash is empty.' or 'Nothing found.'")]
        public TMP_Text Empty = null!;

        private readonly List<ShopRowView> _rows = new List<ShopRowView>();
        // "Rank 0", "Rank 1", …: each made once.
        private readonly List<string> _rankHeaders = new List<string>();
        // The line each row shows; -1 for none.
        private int[] _lines = Array.Empty<int>();
        private UiConfig _config = null!;
        private Tooltip _tooltip = null!;
        // What was drawn last; a tab shown anew draws everything.
        private uint _version;
        private uint _orderVersion;
        private uint _shopVersion;
        private long _gold = -1;
        private int _firstRow = -1;
        private int _count = -1;
        private string _empty = "";
        private string _intoLabel = "";
        private bool _isIntoUsable = true;

        public IReadOnlyList<ShopRowView> Rows => _rows;

        public ShopTab Tab { get; private set; }

        /// <summary>The first line shown.</summary>
        public int FirstRow => Math.Max(_firstRow, 0);

        public Action<ShopTab>? TabClicked { get; set; }

        public Action? IntoClicked { get; set; }

        /// <summary>A row's button was clicked.</summary>
        public Action<int>? ButtonClicked { get; set; }

        /// <summary>The line a row shows on the tab; -1 for none.</summary>
        public int LineOf(int row)
        {
            return _lines[row];
        }

        /// <summary>Once, when the view is made: as many rows as the list shows at once.</summary>
        public void Attach(UiConfig config, SlotLooks looks, Tooltip tooltip, ItemTooltip itemTooltip, ItemText itemText)
        {
            _config = config;
            _tooltip = tooltip;
            RowTemplate.gameObject.SetActive(false);
            int count = Mathf.RoundToInt(Scroll.viewport.rect.height / Pitch);
            _lines = new int[count];
            for (int i = 0; i < count; i++)
            {
                int index = i;
                var row = Instantiate(RowTemplate, RowTemplate.transform.parent, false);
                row.name = $"Row{i}";
                row.Attach(config, looks, tooltip, itemTooltip, itemText);
                row.Button.onClick.AddListener(() => ButtonClicked?.Invoke(index));
                _rows.Add(row);
                _lines[i] = -1;
            }

            TitleTip.Attach(tooltip);
            Frame.SetTitle(Title);
            Into.Attach(config);
            Into.onClick.AddListener(() => IntoClicked?.Invoke());
            IntoTip.Attach(tooltip, IntoName, IntoDescription);
            Search.Attach(config);
            Empty.color = config.DisabledTextColor;
            for (int i = 0; i < Tabs.Length; i++)
            {
                var tab = (ShopTab)i;
                Tabs[i].onClick.AddListener(() => TabClicked?.Invoke(tab));
            }

            Present(ShopTab.Buy);
        }

        /// <summary>Nothing of the last opening: on Buy, no row drawn, the search empty, the list at its top.</summary>
        public void Forget()
        {
            TabClicked = null;
            IntoClicked = null;
            ButtonClicked = null;
            for (int i = 0; i < _rows.Count; i++)
            {
                _rows[i].Forget();
                _rows[i].gameObject.SetActive(false);
                _lines[i] = -1;
            }

            Search.Forget();
            _intoLabel = "";
            _isIntoUsable = true;
            Into.interactable = true;
            IntoTip.Say(IntoName, IntoDescription);
            Present(ShopTab.Buy);
        }

        /// <summary>Shows a tab from its top; its rows are drawn at the next draw.</summary>
        public void ShowTab(ShopTab tab)
        {
            if (tab != Tab)
            {
                Present(tab);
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

        /// <summary>The shop's goods: headers and items with the price of one, in the warning color while the gold is short.</summary>
        public void DrawBuy(ObservableData<ShopSnapshot> data, long gold)
        {
            var shop = data.Value;
            if (!Scrolled(shop.Goods.Count, data.Version, 0, 0, gold))
            {
                return;
            }

            for (int i = 0; i < _rows.Count; i++)
            {
                int line = Place(i, shop.Goods.Count);
                if (line < 0)
                {
                    continue;
                }

                var good = shop.Goods[line];
                if (good.IsHeader)
                {
                    _rows[i].ShowHeader(HeaderOf(good));
                    continue;
                }

                long price = shop.Rules.CalculateBuyPrice(good.Price, 1);
                long stack = shop.Rules.CalculateBuyPrice(good.Price, good.StackSize);
                var tip = new RowTip(RowTipKind.BuyStack, good.StackSize, stack, stack > gold);
                _rows[i].ShowItem(new SlotItem(good.Item, 1, default, 0, false), price, price > gold, BuyLabel, true, tip);
            }

            ShowEmpty(shop.Goods.Count == 0 ? "Nothing for sale." : "");
        }

        /// <summary>The stash's items in the order's order, with the price one sells for; locked or unsold ones off.</summary>
        public void DrawSell(StashOrder order, ObservableData<StashSnapshot> stashData, ObservableData<ShopSnapshot> shopData)
        {
            var stash = stashData.Value;
            var shop = shopData.Value;
            if (!Scrolled(order.Count, stashData.Version, order.Version, shopData.Version, 0))
            {
                return;
            }

            for (int i = 0; i < _rows.Count; i++)
            {
                int line = Place(i, order.Count);
                if (line < 0)
                {
                    continue;
                }

                var item = stash.Items[order.IndexAt(line)];
                shop.TryGetPrice(item.Id, out var price);
                var tip = item.IsLocked ? new RowTip(RowTipKind.Locked)
                    : !price.IsSellable ? new RowTip(RowTipKind.NotBought)
                    : new RowTip(RowTipKind.SellStack, item.Count, shop.Rules.CalculateSellPrice(price.Price, item.Count));
                _rows[i].ShowItem(item, shop.Rules.CalculateSellPrice(price.Price, 1), false, SellLabel, !item.IsLocked && price.IsSellable, tip);
            }

            ShowEmpty(order.Count > 0 ? "" : order.Total == 0 ? "The stash is empty." : "Nothing found.");
        }

        /// <summary>The recent sales, newest first, with what each paid; in the warning color while the gold is short.</summary>
        public void DrawBuyback(ObservableData<ShopSnapshot> data, long gold)
        {
            var shop = data.Value;
            if (!Scrolled(shop.Sales.Count, data.Version, 0, 0, gold))
            {
                return;
            }

            for (int i = 0; i < _rows.Count; i++)
            {
                int line = Place(i, shop.Sales.Count);
                if (line >= 0)
                {
                    var sale = shop.Sales[line];
                    _rows[i].ShowItem(sale.Item, sale.Price, sale.Price > gold, BuybackLabel, true, default);
                }
            }

            ShowEmpty(shop.Sales.Count == 0 ? "Nothing sold yet." : "");
        }

        private void Present(ShopTab tab)
        {
            Tab = tab;
            Into.gameObject.SetActive(tab == ShopTab.Buy);
            Search.gameObject.SetActive(tab == ShopTab.Sell);
            for (int i = 0; i < Tabs.Length; i++)
            {
                bool isChosen = i == (int)tab;
                Tabs[i].Choose(isChosen);
                TabLabels[i].color = isChosen ? _config.TitleColor : _config.TextColor;
                // The chosen tab joins the list under it; the others stand on its edge, higher.
                var rect = (RectTransform)Tabs[i].transform;
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, isChosen ? 0f : _config.TabLift);
            }

            Scroll.Rewind();
            _version = 0;
            _orderVersion = 0;
            _shopVersion = 0;
            _gold = -1;
            _firstRow = -1;
            _count = -1;
            // The tooltip may be gone before this, with the scene.
            if (_tooltip != null && _tooltip.Hovered != null && _tooltip.Hovered.IsChildOf(Scroll.transform))
            {
                _tooltip.Hide();
            }
        }

        /// <summary>
        /// The list's height for a count of lines and the first line shown; whether the rows are to be drawn: what they show
        /// changed or the list scrolled by a row.
        /// </summary>
        /// <param name="version">The version of what the tab lists.</param>
        /// <param name="orderVersion">The version of what orders it (the Sell tab's order); 0 for none.</param>
        /// <param name="shopVersion">The version of the shop that prices it, when it isn't what the tab lists (the Sell tab); 0 for none.</param>
        /// <param name="gold">The gold the prices are held against; 0 for a tab that doesn't.</param>
        private bool Scrolled(int count, uint version, uint orderVersion, uint shopVersion, long gold)
        {
            if (count != _count)
            {
                _count = count;
                var content = Scroll.content;
                content.sizeDelta = new Vector2(content.sizeDelta.x, count * Pitch);
            }

            int firstRow = Mathf.Clamp(Mathf.RoundToInt(Scroll.content.anchoredPosition.y / Pitch), 0, Math.Max(count - 1, 0));
            if (version == _version && orderVersion == _orderVersion && shopVersion == _shopVersion && gold == _gold && firstRow == _firstRow)
            {
                return false;
            }

            _version = version;
            _orderVersion = orderVersion;
            _shopVersion = shopVersion;
            _gold = gold;
            _firstRow = firstRow;
            return true;
        }

        /// <summary>Puts a row at its line; hides it, and returns -1, past the last line.</summary>
        private int Place(int row, int count)
        {
            int line = _firstRow + row;
            var view = _rows[row];
            if (line >= count)
            {
                _lines[row] = -1;
                if (view.gameObject.activeSelf)
                {
                    view.gameObject.SetActive(false);
                }

                return -1;
            }

            _lines[row] = line;
            var rect = (RectTransform)view.transform;
            var position = new Vector2(0f, -line * Pitch);
            if (rect.anchoredPosition != position)
            {
                rect.anchoredPosition = position;
            }

            if (!view.gameObject.activeSelf)
            {
                view.gameObject.SetActive(true);
            }

            return line;
        }

        /// <summary>A group's header as the list words it: "Rank 1", or "Other".</summary>
        private string HeaderOf(in ShopLine line)
        {
            if (line.IsOther)
            {
                return Other;
            }

            while (_rankHeaders.Count <= line.Rank)
            {
                _rankHeaders.Add($"Rank {_rankHeaders.Count}");
            }

            return _rankHeaders[line.Rank];
        }

        private void ShowEmpty(string text)
        {
            if (ReferenceEquals(text, _empty))
            {
                return;
            }

            _empty = text;
            Empty.gameObject.SetActive(text.Length > 0);
            Empty.SetText(text);
        }
    }
}
