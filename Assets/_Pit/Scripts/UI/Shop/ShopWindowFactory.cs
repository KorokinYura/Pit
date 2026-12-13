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
    /// <summary>Makes the shop window, a global one: one window at a time, so it shares the stash window's order.</summary>
    public sealed class ShopWindowFactory : IWindowFactory
    {
        private readonly ShopReader _reader;
        private readonly StashReader _stash;
        private readonly StashOrder _order;
        private readonly WatchedLocation _watched;
        private readonly Selection _selection;
        private readonly RosterReader _roster;
        private readonly IShopCommandSender _shop;
        private readonly UiConfig _config;
        private readonly SlotLooks _looks;
        private readonly Tooltip _tooltip;
        private readonly ItemTooltip _itemTooltip;
        private readonly ItemText _itemText;
        private readonly ItemCard _card;
        private readonly Controls _controls;

        public ShopWindowFactory(ShopReader reader, StashReader stash, StashOrder order, WatchedLocation watched, Selection selection, RosterReader roster, IShopCommandSender shop, UiConfig config, SlotLooks looks, Tooltip tooltip, ItemTooltip itemTooltip, ItemText itemText, ItemCard card, Controls controls)
        {
            _reader = reader;
            _stash = stash;
            _order = order;
            _watched = watched;
            _selection = selection;
            _roster = roster;
            _shop = shop;
            _config = config;
            _looks = looks;
            _tooltip = tooltip;
            _itemTooltip = itemTooltip;
            _itemText = itemText;
            _card = card;
            _controls = controls;
        }

        public WindowId Id => WindowId.Shop;

        public void Prepare(WindowView view)
        {
            view.GetComponent<ShopView>().Attach(_config, _looks, _tooltip, _itemTooltip, _itemText);
        }

        public IWindow Create(WindowView view, Entity character, IWindowOpener windows)
        {
            _order.Reset();
            return new ShopController(view.GetComponent<ShopView>(), _reader, _stash, _order, _watched, _selection, _roster, _shop, _card, _controls, windows);
        }
    }
}
