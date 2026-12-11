using Pit.Presentation;
using Pit.Presentation.Items;
using Pit.Presentation.Roster;
using Pit.Presentation.Units;
using Pit.UI.Common;
using Pit.UI.Inventory;
using Pit.UI.Windowing;
using Unity.Entities;

namespace Pit.UI.Enhancing
{
    /// <summary>Makes the enhancement windows.</summary>
    public sealed class EnhancementWindowFactory : IWindowFactory
    {
        private readonly World _world;
        private readonly RosterReader _roster;
        private readonly TickClock _clock;
        private readonly UiConfig _config;
        private readonly ContentAssetIndex _assets;
        private readonly SlotLooks _looks;
        private readonly Tooltip _tooltip;
        private readonly ItemTooltip _itemTooltip;
        private readonly ItemText _text;
        private readonly UiDrag _drag;
        private readonly ConfirmDialog _confirm;
        private readonly ItemOrders _orders;
        private readonly EnhancementChoice _choice;

        public EnhancementWindowFactory(World world, RosterReader roster, TickClock clock, UiConfig config, ContentAssetIndex assets, SlotLooks looks, Tooltip tooltip, ItemTooltip itemTooltip, ItemText text, UiDrag drag, ConfirmDialog confirm, ItemOrders orders, EnhancementChoice choice)
        {
            _world = world;
            _roster = roster;
            _clock = clock;
            _config = config;
            _assets = assets;
            _looks = looks;
            _tooltip = tooltip;
            _itemTooltip = itemTooltip;
            _text = text;
            _drag = drag;
            _confirm = confirm;
            _orders = orders;
            _choice = choice;
        }

        public WindowId Id => WindowId.Enhancement;

        public IWindow Create(WindowView view, Entity character, IWindowOpener windows)
        {
            var content = view.GetComponent<EnhancementView>();
            content.Attach(_config, _looks, _tooltip, _itemTooltip, _text);
            var reader = new EnhancementReader(_world, new ItemsReader(_world, _roster, character), _clock, _config, _assets);
            return new EnhancementController(content, character, reader, _clock, _orders, _choice, _assets, _drag, _confirm);
        }
    }
}
