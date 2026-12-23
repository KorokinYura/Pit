using Pit.Commands;
using Pit.Presentation;
using Pit.Presentation.Items;
using Pit.Presentation.Roster;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.UI.Common;
using Pit.UI.Windowing;
using Unity.Entities;

namespace Pit.UI.Skills
{
    /// <summary>Makes the skills windows.</summary>
    public sealed class SkillsWindowFactory : IWindowFactory
    {
        private readonly World _world;
        private readonly RosterReader _roster;
        private readonly StashCounts _stash;
        private readonly TickClock _clock;
        private readonly ICharacterCommandSender _commands;
        private readonly UiConfig _config;
        private readonly ContentAssetIndex _assets;
        private readonly SlotLooks _looks;
        private readonly Tooltip _tooltip;
        private readonly SkillTooltip _skillTooltip;
        private readonly SkillNeedsText _needsText;
        private readonly UiDrag _drag;
        // One for every window, owned by the world and disposed with it.
        private readonly EntityQuery _content;

        public SkillsWindowFactory(World world, RosterReader roster, StashCounts stash, TickClock clock, ICharacterCommandSender commands, UiConfig config, ContentAssetIndex assets, SlotLooks looks, Tooltip tooltip, SkillTooltip skillTooltip, SkillNeedsText needsText, UiDrag drag)
        {
            _world = world;
            _roster = roster;
            _stash = stash;
            _clock = clock;
            _commands = commands;
            _config = config;
            _assets = assets;
            _looks = looks;
            _tooltip = tooltip;
            _skillTooltip = skillTooltip;
            _needsText = needsText;
            _drag = drag;
            _content = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
        }

        public WindowId Id => WindowId.Skills;

        public void Prepare(WindowView view)
        {
            view.GetComponent<SkillsView>().Attach(_config, _assets, _looks, _tooltip, _skillTooltip, _needsText);
        }

        public IWindow Create(WindowView view, Entity character, IWindowOpener windows)
        {
            var content = view.GetComponent<SkillsView>();
            return new SkillsController(content, character, new SkillsReader(_world, _roster, _stash, _assets, _content, character), _clock, _commands, _assets, _drag);
        }
    }
}
