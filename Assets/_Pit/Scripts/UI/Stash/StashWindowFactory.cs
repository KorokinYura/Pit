using Pit.Presentation;
using Pit.Presentation.Follow;
using Pit.Presentation.Input;
using Pit.Presentation.Items;
using Pit.Presentation.Map;
using Pit.Presentation.Roster;
using Pit.UI.Common;
using Pit.UI.Windowing;
using Unity.Entities;

namespace Pit.UI.Stash
{
    /// <summary>Makes the stash window, a global one. Each opening starts with the order by kind and no search (Task 14f's rule).</summary>
    public sealed class StashWindowFactory : IWindowFactory
    {
        private readonly StashReader _reader;
        private readonly StashOrder _order;
        private readonly WatchedLocation _watched;
        private readonly Selection _selection;
        private readonly RosterReader _roster;
        private readonly ItemOrders _orders;
        private readonly ContentAssetIndex _assets;
        private readonly UiConfig _config;
        private readonly SlotLooks _looks;
        private readonly Tooltip _tooltip;
        private readonly ItemTooltip _itemTooltip;
        private readonly UiDrag _drag;
        private readonly ItemCard _card;
        private readonly EnhancementChoice _choice;
        private readonly Controls _controls;

        public StashWindowFactory(StashReader reader, StashOrder order, WatchedLocation watched, Selection selection, RosterReader roster, ItemOrders orders, ContentAssetIndex assets, UiConfig config, SlotLooks looks, Tooltip tooltip, ItemTooltip itemTooltip, UiDrag drag, ItemCard card, EnhancementChoice choice, Controls controls)
        {
            _reader = reader;
            _order = order;
            _watched = watched;
            _selection = selection;
            _roster = roster;
            _orders = orders;
            _assets = assets;
            _config = config;
            _looks = looks;
            _tooltip = tooltip;
            _itemTooltip = itemTooltip;
            _drag = drag;
            _card = card;
            _choice = choice;
            _controls = controls;
        }

        public WindowId Id => WindowId.Stash;

        public void Prepare(WindowView view)
        {
            view.GetComponent<StashView>().Attach(_config, _looks, _tooltip, _itemTooltip);
        }

        public IWindow Create(WindowView view, Entity character, IWindowOpener windows)
        {
            _order.Reset();
            return new StashController(view.GetComponent<StashView>(), _reader, _order, _watched, _selection, _roster, _orders, _assets, _drag, _card, _choice, _controls, _config, windows);
        }
    }
}
