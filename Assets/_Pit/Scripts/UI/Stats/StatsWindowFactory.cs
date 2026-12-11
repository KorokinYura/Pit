using Pit.Presentation.Input;
using Pit.Presentation.Roster;
using Pit.Presentation.Stats;
using Pit.Presentation.Units;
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
        private readonly SearchRadiusEdits _search;
        private readonly UiConfig _config;
        private readonly Tooltip _tooltip;

        public StatsWindowFactory(World world, RosterReader roster, TickClock clock, HealThresholdEdits heal, SearchRadiusEdits search, UiConfig config, Tooltip tooltip)
        {
            _world = world;
            _roster = roster;
            _clock = clock;
            _heal = heal;
            _search = search;
            _config = config;
            _tooltip = tooltip;
        }

        public WindowId Id => WindowId.Stats;

        public IWindow Create(WindowView view, Entity character, IWindowOpener windows)
        {
            var content = view.GetComponent<StatsView>();
            content.Attach(_config, _tooltip);
            return new StatsController(content, character, new StatsReader(_world, _roster, character), _clock, _heal, _search);
        }
    }
}
