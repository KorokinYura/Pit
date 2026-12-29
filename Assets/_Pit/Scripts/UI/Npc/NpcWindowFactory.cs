using Pit.Commands;
using Pit.Presentation;
using Pit.Presentation.Input;
using Pit.Presentation.Roster;
using Pit.Presentation.Units;
using Pit.UI.Common;
using Pit.UI.Quests;
using Pit.UI.Windowing;
using Unity.Entities;

namespace Pit.UI.Npc
{
    /// <summary>Makes the window of the newest talk (<see cref="NpcTalk"/>), a free one: one for all NPCs.</summary>
    public sealed class NpcWindowFactory : IWindowFactory
    {
        private readonly NpcTalk _talk;
        private readonly NpcQuests _quests;
        private readonly TickClock _clock;
        private readonly IQuestCommandSender _sender;
        private readonly Rejections _rejections;
        private readonly UiConfig _config;
        private readonly ContentAssetIndex _assets;
        private readonly SlotLooks _looks;
        private readonly Tooltip _tooltip;
        private readonly ItemTooltip _itemTooltip;
        private readonly ItemCard _card;

        public NpcWindowFactory(NpcTalk talk, NpcQuests quests, TickClock clock, IQuestCommandSender sender, Rejections rejections, UiConfig config, ContentAssetIndex assets, SlotLooks looks, Tooltip tooltip, ItemTooltip itemTooltip, ItemCard card)
        {
            _talk = talk;
            _quests = quests;
            _clock = clock;
            _sender = sender;
            _rejections = rejections;
            _config = config;
            _assets = assets;
            _looks = looks;
            _tooltip = tooltip;
            _itemTooltip = itemTooltip;
            _card = card;
        }

        public WindowId Id => WindowId.Npc;

        public void Prepare(WindowView view)
        {
            view.GetComponent<NpcView>().Attach(_config, _assets, new QuestLines(_assets), _looks, _tooltip, _itemTooltip);
        }

        public IWindow Create(WindowView view, Entity character, IWindowOpener windows)
        {
            return new NpcController(view.GetComponent<NpcView>(), _talk, _quests, _clock, _sender, _rejections, _assets, _config, _card, windows);
        }
    }
}
