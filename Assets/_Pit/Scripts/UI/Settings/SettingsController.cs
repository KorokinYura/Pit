using Pit.Commands;
using Pit.Presentation.Settings;
using Pit.UI.Windowing;
using Unity.Entities;

namespace Pit.UI.Settings
{
    /// <summary>
    /// The settings window, a free one (decision 60): it opens on the category last shown, and every change writes its
    /// line's setting and saves the settings once, at once (no Apply or Cancel). Reset to defaults puts the open category
    /// back; Save and quit asks the game's exit, once a frame, labelled Quit while the session can't save (<see cref="LoadStatus.CanSave"/>).
    /// </summary>
    public sealed class SettingsController : IWindow
    {
        private readonly SettingsView _view;
        private readonly SettingsCatalog _catalog;
        private readonly SettingsPage _page;
        private readonly GameSettings _settings;
        private readonly ISettingsStore _store;
        private readonly IGameExit _exit;
        private readonly LoadStatus _load;
        private bool _hasQuit;

        public SettingsController(SettingsView view, SettingsCatalog catalog, SettingsPage page, GameSettings settings, ISettingsStore store, IGameExit exit, LoadStatus load)
        {
            _view = view;
            _catalog = catalog;
            _page = page;
            _settings = settings;
            _store = store;
            _exit = exit;
            _load = load;
            view.CategoryClicked = Choose;
            view.LineChanged = Change;
            view.ResetClicked = ResetCategory;
            view.QuitClicked = Quit;
            view.Show(page.Category);
        }

        public WindowId Id => WindowId.Settings;

        public WindowKind Kind => WindowKind.Free;

        public Entity Character => Entity.Null;

        /// <summary>Draws the open category's values, Reset to defaults and the quit's label; only what changed is written.</summary>
        public void Refresh(float now)
        {
            _hasQuit = false;
            var category = _catalog.Categories[_page.Category];
            var lines = _view.LinesOf(_page.Category);
            int index = 0;
            for (int section = 0; section < category.Sections.Count; section++)
            {
                var sectionLines = category.Sections[section].Lines;
                for (int line = 0; line < sectionLines.Count; line++)
                {
                    lines[index++].Draw(sectionLines[line].Get());
                }
            }

            _view.DrawReset(!category.IsDefault);
            // A session that never saves (SaveSession: an unread save, a repaired one not copied) only quits.
            _view.DrawQuit(_load.CanSave);
        }

        public void Close()
        {
        }

        private void Choose(int category)
        {
            _page.Category = category;
            _view.Show(category);
        }

        private void Change(SettingsLine line, int value)
        {
            if (value == line.Get())
            {
                return;
            }

            line.Set(value);
            _store.Save(_settings);
        }

        private void ResetCategory()
        {
            var category = _catalog.Categories[_page.Category];
            if (category.IsDefault)
            {
                return;
            }

            category.Reset();
            _store.Save(_settings);
        }

        private void Quit()
        {
            if (_hasQuit)
            {
                return;
            }

            _hasQuit = true;
            _exit.SaveAndQuit();
        }
    }
}
