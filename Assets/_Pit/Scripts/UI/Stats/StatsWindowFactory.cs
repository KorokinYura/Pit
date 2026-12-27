using Pit.Commands;
using Pit.Presentation.Input;
using Pit.Presentation.Roster;
using Pit.Presentation.Stats;
using Pit.Presentation.Units;
using Pit.Sim.AI;
using Pit.Sim.Stats;
using Pit.UI.Common;
using Pit.UI.Windowing;
using Unity.Entities;

namespace Pit.UI.Stats
{
    /// <summary>Makes the stats windows.</summary>
    public sealed class StatsWindowFactory : IWindowFactory
    {
        private readonly World _world;
        private readonly RosterReader _roster;
        private readonly TickClock _clock;
        private readonly HealThresholdEdits _heal;
        private readonly ManaThresholdEdits _mana;
        private readonly SearchRadiusEdits _search;
        private readonly ICharacterCommandSender _commands;
        private readonly UiConfig _config;
        private readonly ContentFacts _facts;
        private readonly Tooltip _tooltip;
        // For every window, owned by the world and disposed with it.
        private readonly EntityQuery _rules;
        private readonly EntityQuery _statRules;

        public StatsWindowFactory(World world, RosterReader roster, TickClock clock, HealThresholdEdits heal, ManaThresholdEdits mana, SearchRadiusEdits search, ICharacterCommandSender commands, UiConfig config, ContentFacts facts, Tooltip tooltip)
        {
            _world = world;
            _roster = roster;
            _clock = clock;
            _heal = heal;
            _mana = mana;
            _search = search;
            _commands = commands;
            _config = config;
            _facts = facts;
            _tooltip = tooltip;
            _rules = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<DecisionRules>());
            _statRules = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<StatRules>());
        }

        public WindowId Id => WindowId.Stats;

        public void Prepare(WindowView view)
        {
            view.GetComponent<StatsView>().Attach(_config, _facts, _tooltip);
        }

        public IWindow Create(WindowView view, Entity character, IWindowOpener windows)
        {
            var content = view.GetComponent<StatsView>();
            return new StatsController(content, character, new StatsReader(_world, _roster, _rules, _statRules, character), _clock, _heal, _mana, _search, _commands);
        }
    }
}
