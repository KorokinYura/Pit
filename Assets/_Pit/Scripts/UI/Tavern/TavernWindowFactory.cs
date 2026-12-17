using System;
using Pit.Commands;
using Pit.Presentation;
using Pit.Presentation.Input;
using Pit.Presentation.Map;
using Pit.Presentation.Roster;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.Sim.Economy;
using Pit.Sim.Progression;
using Pit.UI.Common;
using Pit.UI.Windowing;
using Unity.Entities;

namespace Pit.UI.Tavern
{
    /// <summary>
    /// Makes the tavern window, a global building window (decision 45). Its queries and its usable names are made once
    /// here; each opening gets its own read and its own randomness, a seed drawn from <see cref="Environment.TickCount"/>
    /// (decision 50: never the simulation's), and starts on Hire.
    /// </summary>
    public sealed class TavernWindowFactory : IWindowFactory
    {
        private readonly RosterReader _roster;
        private readonly TickClock _clock;
        private readonly ISimCommandSender _sender;
        private readonly Rejections _rejections;
        private readonly ContentAssetIndex _assets;
        private readonly WatchedLocation _watched;
        private readonly UiConfig _config;
        private readonly PresentationConfig _look;
        private readonly UnitStyler _styler;
        private readonly Tooltip _tooltip;
        private readonly TavernNames _names;
        private readonly EntityQuery _content;
        private readonly EntityQuery _economy;
        private readonly EntityQuery _leveling;

        public TavernWindowFactory(World world, RosterReader roster, TickClock clock, ISimCommandSender sender, Rejections rejections, ContentAssetIndex assets, WatchedLocation watched, UiConfig config, PresentationConfig look, UnitStyler styler, Tooltip tooltip)
        {
            _roster = roster;
            _clock = clock;
            _sender = sender;
            _rejections = rejections;
            _assets = assets;
            _watched = watched;
            _config = config;
            _look = look;
            _styler = styler;
            _tooltip = tooltip;
            _names = new TavernNames(assets, config);
            // Owned by the world and disposed with it.
            _content = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            _economy = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<EconomyRules>());
            _leveling = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<LevelingRules>());
        }

        public WindowId Id => WindowId.Tavern;

        public void Prepare(WindowView view)
        {
            var tavern = view.GetComponent<TavernView>();
            tavern.Attach(_config, _assets, _tooltip, new PortraitLook(_styler, _look, _config, tavern.Portrait));
        }

        public IWindow Create(WindowView view, Entity character, IWindowOpener windows)
        {
            var reader = new TavernReader(_roster, _assets, _content, _economy, _leveling);
            return new TavernController(view.GetComponent<TavernView>(), reader, _names, _clock, _sender, _rejections, _watched, _config, windows, (uint)Environment.TickCount);
        }
    }
}
