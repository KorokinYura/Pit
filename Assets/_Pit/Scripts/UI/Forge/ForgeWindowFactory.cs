using Pit.Commands;
using Pit.Presentation;
using Pit.Presentation.Input;
using Pit.Presentation.Items;
using Pit.Presentation.Map;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.Sim.Crafting;
using Pit.Sim.Economy;
using Pit.UI.Common;
using Pit.UI.Windowing;
using Unity.Entities;

namespace Pit.UI.Forge
{
    /// <summary>
    /// Makes the forge window, a global building window (decision 40): one window at a time, so it shares the stash's and
    /// the shop's order, which each opening resets. Its queries are built once here; each opening gets its own read and
    /// Dismantle page and starts on Craft at the first recipe, the category All, the searches empty, the count 1, the
    /// Dismantle list empty, every grid and list at its top and the line empty.
    /// </summary>
    public sealed class ForgeWindowFactory : IWindowFactory
    {
        private readonly StashCounts _stash;
        private readonly StashReader _stashReader;
        private readonly StashOrder _order;
        private readonly TickClock _clock;
        private readonly ICraftCommandSender _sender;
        private readonly IItemCommandSender _items;
        private readonly Rejections _rejections;
        private readonly ContentAssetIndex _assets;
        private readonly ItemCategories _categories;
        private readonly WatchedLocation _watched;
        private readonly UiConfig _config;
        private readonly SlotLooks _looks;
        private readonly KnownRecipes _recipes;
        private readonly Tooltip _tooltip;
        private readonly ItemTooltip _itemTooltip;
        private readonly ItemCard _card;
        private readonly ConfirmDialog _confirm;
        private readonly DismantleTips _tips;
        private readonly EntityQuery _content;
        private readonly EntityQuery _crafted;
        private readonly EntityQuery _economy;
        private readonly EntityQuery _answers;

        public ForgeWindowFactory(World world, StashCounts stash, StashReader stashReader, StashOrder order, TickClock clock, ICraftCommandSender sender, IItemCommandSender items, Rejections rejections, ContentAssetIndex assets, ItemCategories categories, WatchedLocation watched, UiConfig config, SlotLooks looks, Tooltip tooltip, ItemTooltip itemTooltip, ItemText itemText, ItemCard card, ConfirmDialog confirm, KnownRecipes recipes)
        {
            _stash = stash;
            _stashReader = stashReader;
            _order = order;
            _clock = clock;
            _sender = sender;
            _items = items;
            _rejections = rejections;
            _assets = assets;
            _categories = categories;
            _watched = watched;
            _config = config;
            _looks = looks;
            _tooltip = tooltip;
            _itemTooltip = itemTooltip;
            _card = card;
            _confirm = confirm;
            _recipes = recipes;
            _tips = new DismantleTips(itemText);
            // Owned by the world and disposed with it.
            _content = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            _crafted = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ItemCraftedEvent>());
            _economy = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<EconomyRules>());
            _answers = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ShopDealAnswers>());
        }

        public WindowId Id => WindowId.Forge;

        public void Prepare(WindowView view)
        {
            view.GetComponent<ForgeView>().Attach(_config, _assets, _looks, _tooltip, _itemTooltip, _categories);
        }

        public IWindow Create(WindowView view, Entity character, IWindowOpener windows)
        {
            _order.Reset();
            var forge = view.GetComponent<ForgeView>();
            var reader = new ForgeReader(_stash, _recipes, _assets, _clock, _content, _crafted, _economy, _answers);
            var dismantle = new DismantlePage(forge, reader, _stashReader, _order, _tips, _items, _config.DismantleListCapacity);
            return new ForgeController(forge, reader, _clock, _sender, _rejections, _assets, _categories, _watched, _config, _card, windows, dismantle, _confirm);
        }
    }
}
