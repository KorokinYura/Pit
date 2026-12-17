using Pit.Commands;
using Pit.Presentation;
using Pit.Presentation.Input;
using Pit.Presentation.Roster;
using Pit.Presentation.Units;
using Pit.UI.Common;
using Pit.UI.Windowing;
using Unity.Entities;

namespace Pit.UI.Quests
{
    /// <summary>
    /// Makes the quests window, a free one (decision 32). Its read is the one shared with the group panel's mark, which
    /// UiLoop syncs every frame. Each opening starts from the list's and the details' top with no quest chosen and an empty
    /// line, on Taken while a quest is taken, else on Available.
    /// </summary>
    public sealed class QuestsWindowFactory : IWindowFactory
    {
        private readonly QuestsReader _reader;
        private readonly TickClock _clock;
        private readonly IQuestCommandSender _sender;
        private readonly Rejections _rejections;
        private readonly UiConfig _config;
        private readonly ContentAssetIndex _assets;
        private readonly QuestLines _lines;
        private readonly SlotLooks _looks;
        private readonly Tooltip _tooltip;
        private readonly ItemTooltip _itemTooltip;
        private readonly ItemCard _card;
        private readonly ConfirmDialog _confirm;

        public QuestsWindowFactory(QuestsReader reader, TickClock clock, IQuestCommandSender sender, Rejections rejections, UiConfig config, ContentAssetIndex assets, SlotLooks looks, Tooltip tooltip, ItemTooltip itemTooltip, ItemCard card, ConfirmDialog confirm)
        {
            _reader = reader;
            _clock = clock;
            _sender = sender;
            _rejections = rejections;
            _config = config;
            _assets = assets;
            _lines = new QuestLines(assets);
            _looks = looks;
            _tooltip = tooltip;
            _itemTooltip = itemTooltip;
            _card = card;
            _confirm = confirm;
        }

        public WindowId Id => WindowId.Quests;

        public void Prepare(WindowView view)
        {
            view.GetComponent<QuestsView>().Attach(_config, _assets, _lines, _looks, _tooltip, _itemTooltip);
        }

        public IWindow Create(WindowView view, Entity character, IWindowOpener windows)
        {
            return new QuestsController(view.GetComponent<QuestsView>(), _reader, _clock, _sender, _rejections, _assets, _config, _confirm, _card);
        }
    }
}
