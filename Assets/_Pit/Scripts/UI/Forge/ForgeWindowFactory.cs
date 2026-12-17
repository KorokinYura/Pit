using Pit.Commands;
using Pit.Presentation;
using Pit.Presentation.Input;
using Pit.Presentation.Items;
using Pit.Presentation.Map;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.Sim.Crafting;
using Pit.UI.Common;
using Pit.UI.Windowing;
using Unity.Entities;

namespace Pit.UI.Forge
{
    /// <summary>
    /// Makes the forge window, a global building window (decision 40): one window at a time, so it shares the stash's and
    /// the shop's order. Its queries are built once here; each opening gets its own read and starts on Craft at the first
    /// recipe, the category All, the search empty, the count 1, the list at its top and the line empty.
    /// </summary>
    public sealed class ForgeWindowFactory : IWindowFactory
    {
        private readonly StashCounts _stash;
        private readonly TickClock _clock;
        private readonly ICraftCommandSender _sender;
        private readonly Rejections _rejections;
        private readonly ContentAssetIndex _assets;
        private readonly ItemCategories _categories;
        private readonly WatchedLocation _watched;
        private readonly UiConfig _config;
        private readonly SlotLooks _looks;
        private readonly Tooltip _tooltip;
        private readonly ItemTooltip _itemTooltip;
        private readonly ItemCard _card;
        private readonly EntityQuery _content;
        private readonly EntityQuery _crafted;

        public ForgeWindowFactory(World world, StashCounts stash, TickClock clock, ICraftCommandSender sender, Rejections rejections, ContentAssetIndex assets, ItemCategories categories, WatchedLocation watched, UiConfig config, SlotLooks looks, Tooltip tooltip, ItemTooltip itemTooltip, ItemCard card)
        {
            _stash = stash;
            _clock = clock;
            _sender = sender;
            _rejections = rejections;
            _assets = assets;
            _categories = categories;
            _watched = watched;
            _config = config;
            _looks = looks;
            _tooltip = tooltip;
            _itemTooltip = itemTooltip;
            _card = card;
            // Owned by the world and disposed with it.
            _content = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            _crafted = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ItemCraftedEvent>());
        }

        public WindowId Id => WindowId.Forge;

        public void Prepare(WindowView view)
        {
            view.GetComponent<ForgeView>().Attach(_config, _assets, _looks, _tooltip, _itemTooltip, _categories);
        }

        public IWindow Create(WindowView view, Entity character, IWindowOpener windows)
        {
            var reader = new ForgeReader(_stash, _assets, _clock, _content, _crafted);
            return new ForgeController(view.GetComponent<ForgeView>(), reader, _clock, _sender, _rejections, _assets, _categories, _watched, _config, _card, windows);
        }
    }
}
