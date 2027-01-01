using Pit.Presentation;
using Pit.Presentation.Input;
using Pit.Presentation.Items;
using Pit.Presentation.Roster;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.UI.Common;
using Pit.UI.Windowing;
using Unity.Entities;

namespace Pit.UI.Inventory
{
    /// <summary>Makes the inventory windows.</summary>
    public sealed class InventoryWindowFactory : IWindowFactory
    {
        private readonly World _world;
        private readonly RosterReader _roster;
        private readonly HandOverReach _handOvers;
        private readonly TickClock _clock;
        private readonly UnitStyler _styler;
        private readonly PresentationConfig _look;
        private readonly UiConfig _config;
        private readonly ContentAssetIndex _assets;
        private readonly SlotLooks _looks;
        private readonly Tooltip _tooltip;
        private readonly ItemTooltip _itemTooltip;
        private readonly UiDrag _drag;
        private readonly ItemCard _card;
        private readonly ItemOrders _orders;
        private readonly BagUse _uses;
        private readonly EnhancementChoice _choice;
        private readonly StashReader _stash;
        private readonly Rejections _rejections;
        private readonly Controls _controls;
        // One for every window, owned by the world and disposed with it.
        private readonly EntityQuery _content;

        public InventoryWindowFactory(World world, RosterReader roster, HandOverReach handOvers, TickClock clock, UnitStyler styler, PresentationConfig look, UiConfig config, ContentAssetIndex assets, SlotLooks looks, Tooltip tooltip, ItemTooltip itemTooltip, UiDrag drag, ItemCard card, ItemOrders orders, BagUse uses, EnhancementChoice choice, StashReader stash, Rejections rejections, Controls controls)
        {
            _world = world;
            _roster = roster;
            _handOvers = handOvers;
            _clock = clock;
            _styler = styler;
            _look = look;
            _config = config;
            _assets = assets;
            _looks = looks;
            _tooltip = tooltip;
            _itemTooltip = itemTooltip;
            _drag = drag;
            _card = card;
            _orders = orders;
            _uses = uses;
            _choice = choice;
            _stash = stash;
            _rejections = rejections;
            _controls = controls;
            _content = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
        }

        public WindowId Id => WindowId.Inventory;

        public void Prepare(WindowView view)
        {
            var content = view.GetComponent<InventoryView>();
            content.Attach(_config, _looks, _tooltip, _itemTooltip, new PortraitLook(_styler, _look, _config, content.Portrait));
        }

        public IWindow Create(WindowView view, Entity character, IWindowOpener windows)
        {
            var content = view.GetComponent<InventoryView>();
            var items = new ItemsReader(_world, _roster, _content, character);
            return new InventoryController(content, character, _handOvers, _clock, items, content.Look, _orders, _uses, _assets, _drag, _card, _choice, _stash, _rejections, _controls, windows);
        }
    }
}
