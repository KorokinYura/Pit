using Pit.Presentation.Settings;

namespace Pit.UI.Settings
{
    /// <summary>
    /// What the settings window does wherever it is shown, in the game and in the main menu: it starts on the category last
    /// shown, every change writes its line's setting and saves the settings once, at once (no Apply or Cancel), and Reset to
    /// defaults puts the open category back.
    /// </summary>
    public sealed class SettingsEdits
    {
        private readonly SettingsView _view;
        private readonly SettingsCatalog _catalog;
        private readonly SettingsPage _page;
        private readonly GameSettings _settings;
        private readonly ISettingsStore _store;

        public SettingsEdits(SettingsView view, SettingsCatalog catalog, SettingsPage page, GameSettings settings, ISettingsStore store)
        {
            _view = view;
            _catalog = catalog;
            _page = page;
            _settings = settings;
            _store = store;
            view.CategoryClicked = Choose;
            view.LineChanged = Change;
            view.ResetClicked = ResetCategory;
            view.Show(page.Category);
        }

        /// <summary>Draws the open category's values and Reset to defaults; only what changed is written.</summary>
        public void Refresh()
        {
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
    }
}
