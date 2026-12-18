using Pit.Commands;
using Pit.Presentation.Follow;
using Pit.Presentation.Map;
using Pit.Presentation.Roster;
using Pit.Presentation.Units;
using Pit.UI;
using Pit.UI.Common;
using Pit.UI.Windowing;
using Unity.Entities;

namespace Pit.DevTools
{
    /// <summary>Makes the Debug window, a free one (decision 71). <see cref="DebugTools"/> adds it to the game's windows.</summary>
    public sealed class DebugWindowFactory : IWindowFactory
    {
        private readonly DevToolsConfig _tools;
        private readonly QuickStart _quickStart;
        private readonly GameSpeed _speed;
        private readonly RejectionLog _rejections;
        private readonly TickClock _clock;
        private readonly WatchedLocation _watched;
        private readonly Selection _selection;
        private readonly UnitViews _units;
        private readonly RosterReader _roster;
        private readonly IDevCommandSender _commands;
        private readonly UiConfig _config;
        private readonly Tooltip _tooltip;

        public DebugWindowFactory(DevToolsConfig tools, QuickStart quickStart, GameSpeed speed, RejectionLog rejections, TickClock clock, WatchedLocation watched, Selection selection, UnitViews units, RosterReader roster, IDevCommandSender commands, UiConfig config, Tooltip tooltip)
        {
            _tools = tools;
            _quickStart = quickStart;
            _speed = speed;
            _rejections = rejections;
            _clock = clock;
            _watched = watched;
            _selection = selection;
            _units = units;
            _roster = roster;
            _commands = commands;
            _config = config;
            _tooltip = tooltip;
        }

        public WindowId Id => WindowId.Debug;

        public void Prepare(WindowView view)
        {
            view.GetComponent<DebugView>().Attach(_tools, _config, _tooltip);
        }

        public IWindow Create(WindowView view, Entity character, IWindowOpener windows)
        {
            return new DebugController(view.GetComponent<DebugView>(), _tools, _quickStart, _speed, _rejections, _clock, _watched, _selection, _units, _roster, _commands);
        }
    }
}
