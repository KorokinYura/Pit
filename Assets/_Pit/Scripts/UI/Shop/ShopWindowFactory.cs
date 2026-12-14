using System;
using Pit.Commands;
using Pit.Presentation.Follow;
using Pit.Presentation.Input;
using Pit.Presentation.Items;
using Pit.Presentation.Map;
using Pit.Presentation.Roster;
using Pit.UI.Common;
using Pit.UI.Windowing;
using Unity.Entities;

namespace Pit.UI.Shop
{
    /// <summary>
    /// Makes the shop window, a global one: one window at a time, so it shares the stash window's order. Each opening gets
    /// its three tabs' pages, with empty lists, on All with no search.
    /// </summary>
    public sealed class ShopWindowFactory : IWindowFactory
    {
        private readonly ShopReader _reader;
        private readonly StashReader _stash;
        private readonly StashOrder _order;
        private readonly ItemCategories _categories;
        private readonly WatchedLocation _watched;
        private readonly Selection _selection;
        private readonly RosterReader _roster;
        private readonly IShopCommandSender _shop;
        private readonly Rejections _rejections;
        private readonly UiConfig _config;
        private readonly SlotLooks _looks;
        private readonly Tooltip _tooltip;
        private readonly ItemTooltip _itemTooltip;
        private readonly ShopTips _tips;
        private readonly ItemCard _card;
        private readonly Controls _controls;

        public ShopWindowFactory(ShopReader reader, StashReader stash, StashOrder order, ItemCategories categories, WatchedLocation watched, Selection selection, RosterReader roster, IShopCommandSender shop, Rejections rejections, UiConfig config, SlotLooks looks, Tooltip tooltip, ItemTooltip itemTooltip, ItemText itemText, ItemCard card, Controls controls)
        {
            _reader = reader;
            _stash = stash;
            _order = order;
            _categories = categories;
            _watched = watched;
            _selection = selection;
            _roster = roster;
            _shop = shop;
            _rejections = rejections;
            _config = config;
            _looks = looks;
            _tooltip = tooltip;
            _itemTooltip = itemTooltip;
            _tips = new ShopTips(itemText);
            _card = card;
            _controls = controls;
        }

        public WindowId Id => WindowId.Shop;

        public void Prepare(WindowView view)
        {
            view.GetComponent<ShopView>().Attach(_config, _looks, _tooltip, _itemTooltip, _categories);
        }

        public IWindow Create(WindowView view, Entity character, IWindowOpener windows)
        {
            _order.Reset();
            var shop = view.GetComponent<ShopView>();
            // Buy and Sell hold ShopListCapacity lines; Buyback's room is the larger of it and BuybackCapacity, so its
            // SetCapacity(BuybackCapacity) is never cut by ShopListCapacity (decision 25, question (b)).
            int capacity = _config.ShopListCapacity;
            int buybackRoom = Math.Max(capacity, _reader.ReadBuybackCapacity());
            var pages = new IShopPage[]
            {
                new BuyPage(shop, _reader, _tips, _shop, capacity, _categories),
                new SellPage(shop, _reader, _stash, _order, _tips, _shop, capacity),
                new BuybackPage(shop, _reader, _tips, _shop, buybackRoom),
            };
            return new ShopController(shop, _reader, _stash, _watched, _selection, _roster, _rejections, _config, _card, _controls, windows, pages);
        }
    }
}
