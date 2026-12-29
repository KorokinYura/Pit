using Pit.Commands;
using Pit.Presentation.Roster;
using Pit.Presentation.Settings;
using Pit.UI.Common;
using Pit.UI.Windowing;
using Unity.Entities;

namespace Pit.UI.Settings
{
    /// <summary>
    /// Makes the settings window, a free one (decision 60). Its view makes every category's rows once, from the catalog;
    /// each opening starts on the category last shown (<see cref="SettingsPage"/>).
    /// </summary>
    public sealed class SettingsWindowFactory : IWindowFactory
    {
        private readonly SettingsCatalog _catalog;
        private readonly SettingsPage _page;
        private readonly GameSettings _settings;
        private readonly ISettingsStore _store;
        private readonly IGameExit _exit;
        private readonly LoadStatus _load;
        private readonly RosterReader _roster;
        private readonly UiConfig _config;
        private readonly Tooltip _tooltip;

        public SettingsWindowFactory(SettingsCatalog catalog, SettingsPage page, GameSettings settings, ISettingsStore store, IGameExit exit, LoadStatus load, RosterReader roster, UiConfig config, Tooltip tooltip)
        {
            _catalog = catalog;
            _page = page;
            _settings = settings;
            _store = store;
            _exit = exit;
            _load = load;
            _roster = roster;
            _config = config;
            _tooltip = tooltip;
        }

        public WindowId Id => WindowId.Settings;

        public void Prepare(WindowView view)
        {
            view.GetComponent<SettingsView>().Attach(_config, _tooltip, _catalog.Categories);
        }

        public IWindow Create(WindowView view, Entity character, IWindowOpener windows)
        {
            return new SettingsController(view.GetComponent<SettingsView>(), _catalog, _page, _settings, _store, _exit, _load, _roster);
        }
    }
}
