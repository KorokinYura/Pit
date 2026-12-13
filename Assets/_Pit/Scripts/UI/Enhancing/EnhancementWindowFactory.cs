using Pit.Presentation;
using Pit.Presentation.Items;
using Pit.Presentation.Roster;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.UI.Common;
using Pit.UI.Windowing;
using Unity.Entities;

namespace Pit.UI.Enhancing
{
    /// <summary>Makes the enhancement windows: a character's, or the stash's when it is keyed by the stash's entity (decision 12).</summary>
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
        private readonly StashReader _stash;
        // One for every window, owned by the world and disposed with it.
        private readonly EntityQuery _rules;
        private readonly EntityQuery _results;
        private readonly EntityQuery _content;

        public EnhancementWindowFactory(World world, RosterReader roster, TickClock clock, UiConfig config, ContentAssetIndex assets, SlotLooks looks, Tooltip tooltip, ItemTooltip itemTooltip, ItemText text, UiDrag drag, ConfirmDialog confirm, ItemOrders orders, EnhancementChoice choice, StashReader stash)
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
            _stash = stash;
            _rules = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<EnhancementRules>());
            _results = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ItemEnhancedEvent>());
            _content = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
        }

        public WindowId Id => WindowId.Enhancement;

        public void Prepare(WindowView view)
        {
            view.GetComponent<EnhancementView>().Attach(_config, _looks, _tooltip, _itemTooltip, _text);
        }

        public IWindow Create(WindowView view, Entity character, IWindowOpener windows)
        {
            var content = view.GetComponent<EnhancementView>();
            IEnhancementItems items = _world.EntityManager.HasComponent<SharedStash>(character) ? new StashItems(_stash) : new CharacterItems(new ItemsReader(_world, _roster, _content, character));
            var reader = new EnhancementReader(_world, items, _rules, _results, _clock, _config, _assets);
            return new EnhancementController(content, character, reader, _clock, _orders, _choice, _assets, _drag, _confirm);
        }
    }
}
