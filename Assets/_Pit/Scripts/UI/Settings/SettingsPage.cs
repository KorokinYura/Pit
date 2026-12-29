namespace Pit.UI.Settings
{
    /// <summary>The settings window's category last shown, kept while the window is closed and between the menu and the game; the first at start.</summary>
    public sealed class SettingsPage
    {
        /// <summary>An index into <see cref="SettingsCatalog.Categories"/>.</summary>
        public int Category { get; set; }
    }
}
