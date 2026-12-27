using Pit.Commands;
using Pit.Presentation;
using Pit.Presentation.Follow;
using Pit.Presentation.Map;
using Pit.Presentation.Roster;
using Pit.Presentation.Units;
using Pit.UI;
using Pit.UI.Common;
using Pit.UI.Windowing;
using Unity.Entities;
using UnityEngine;

namespace Pit.DevTools
{
    /// <summary>Makes the Debug window, a free one (decision 71). <see cref="DebugTools"/> adds it to the game's windows.</summary>
    public sealed class DebugWindowFactory : IWindowFactory
    {
        private const string Title = "Debug";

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
        private readonly DevItems _items;
        private readonly World _world;
        private readonly ContentAssetIndex _assets;
        private readonly UiConfig _config;
        private readonly Tooltip _tooltip;
        private readonly SlotLooks _looks;
        private readonly ItemTooltip _itemTooltip;
        private readonly ItemCategories _categories;

        public DebugWindowFactory(DevToolsConfig tools, QuickStart quickStart, GameSpeed speed, RejectionLog rejections, TickClock clock, WatchedLocation watched, Selection selection, UnitViews units, RosterReader roster, IDevCommandSender commands, DevItems items, World world, ContentAssetIndex assets, UiConfig config, Tooltip tooltip, SlotLooks looks, ItemTooltip itemTooltip, ItemCategories categories)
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
            _items = items;
            _world = world;
            _assets = assets;
            _config = config;
            _tooltip = tooltip;
            _looks = looks;
            _itemTooltip = itemTooltip;
            _categories = categories;
        }

        public WindowId Id => WindowId.Debug;

        public void Prepare(WindowView view)
        {
            view.SetTitle($"{Title} {Application.version}");
            view.GetComponent<DebugView>().Attach(_tools, _config, _tooltip, _looks, _itemTooltip, _categories);
        }

        public IWindow Create(WindowView view, Entity character, IWindowOpener windows)
        {
            return new DebugController(view.GetComponent<DebugView>(), _tools, _quickStart, _speed, _rejections, _clock, _watched, _selection, _units, _roster, _commands, _items, new BagLines(_world, _assets));
        }
    }
}
