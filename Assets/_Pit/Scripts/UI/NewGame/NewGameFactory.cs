using System;
using Pit.Commands;
using Pit.Presentation;
using Pit.Presentation.Input;
using Pit.Presentation.Roster;
using Pit.Presentation.Units;
using Pit.UI.Common;
using Pit.UI.Settings;
using Pit.UI.Tavern;
using Pit.UI.Windowing;
using Unity.Entities;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Pit.UI.NewGame
{
    /// <summary>
    /// Makes the creation screen when a new game needs it: its view on the canvas right under the windows, so those opened
    /// over it (the settings, the tools') stand above, and its controller with a seed drawn from
    /// <see cref="Environment.TickCount"/>.
    /// </summary>
    public sealed class NewGameFactory
    {
        private readonly World _world;
        private readonly RosterReader _roster;
        private readonly TickClock _clock;
        private readonly INewGameCommandSender _sender;
        private readonly IGameExit _exit;
        private readonly Rejections _rejections;
        private readonly ContentAssetIndex _assets;
        private readonly UiConfig _config;
        private readonly PresentationConfig _look;
        private readonly UnitStyler _styler;
        private readonly SlotLooks _slotLooks;
        private readonly Tooltip _tooltip;
        private readonly SkillTooltip _skillTooltip;
        private readonly WindowStack _windows;

        public NewGameFactory(World world, RosterReader roster, TickClock clock, INewGameCommandSender sender, IGameExit exit, Rejections rejections, ContentAssetIndex assets, UiConfig config, PresentationConfig look, UnitStyler styler, SlotLooks slotLooks, Tooltip tooltip, SkillTooltip skillTooltip, WindowStack windows)
        {
            _world = world;
            _roster = roster;
            _clock = clock;
            _sender = sender;
            _exit = exit;
            _rejections = rejections;
            _assets = assets;
            _config = config;
            _look = look;
            _styler = styler;
            _slotLooks = slotLooks;
            _tooltip = tooltip;
            _skillTooltip = skillTooltip;
            _windows = windows;
        }

        public NewGameView CreateView()
        {
            var layer = _windows.Layer;
            var view = Object.Instantiate(_config.NewGamePrefab, layer.parent, false);
            view.transform.SetSiblingIndex(layer.GetSiblingIndex());
            view.Attach(_config, _assets, _slotLooks, _tooltip, _skillTooltip, portrait => new PortraitLook(_styler, _look, _config, portrait));
            return view;
        }

        public NewGameController CreateController(NewGameView view)
        {
            var reader = new TavernReader(_world, _roster, _assets);
            return new NewGameController(view, reader, new TavernNames(_assets, _config), _clock, _sender, _exit, _rejections, _config, (uint)Environment.TickCount);
        }
    }
}
