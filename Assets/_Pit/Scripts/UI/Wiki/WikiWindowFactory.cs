using Pit.Presentation;
using Pit.UI.Common;
using Pit.UI.Windowing;
using Unity.Entities;

namespace Pit.UI.Wiki
{
    /// <summary>Makes the wiki window, a free one; its facts and answers are shared with the dev tools, which offer "Show all".</summary>
    public sealed class WikiWindowFactory : IWindowFactory
    {
        private readonly WikiFacts _facts;
        private readonly WikiKnowledge _knowledge;
        private readonly EnemyNumbersReader _numbers;
        private readonly UiConfig _config;
        private readonly ContentAssetIndex _assets;
        private readonly ItemCategories _categories;
        private readonly ItemText _itemText;
        private readonly SlotLooks _looks;
        private readonly Tooltip _tooltip;
        private readonly ItemTooltip _itemTooltip;

        public WikiWindowFactory(WikiFacts facts, WikiKnowledge knowledge, EnemyNumbersReader numbers, UiConfig config, ContentAssetIndex assets, ItemCategories categories, ItemText itemText, SlotLooks looks, Tooltip tooltip, ItemTooltip itemTooltip)
        {
            _facts = facts;
            _knowledge = knowledge;
            _numbers = numbers;
            _config = config;
            _assets = assets;
            _categories = categories;
            _itemText = itemText;
            _looks = looks;
            _tooltip = tooltip;
            _itemTooltip = itemTooltip;
        }

        public WindowId Id => WindowId.Wiki;

        public void Prepare(WindowView view)
        {
            view.GetComponent<WikiView>().Attach(_config, _assets, _facts, _knowledge, _numbers, _categories, _itemText, _looks, _tooltip, _itemTooltip);
        }

        public IWindow Create(WindowView view, Entity character, IWindowOpener windows)
        {
            return new WikiController(view.GetComponent<WikiView>(), _facts, _knowledge, _assets, _categories);
        }
    }
}
