namespace Pit.Presentation.Settings
{
    /// <summary>Keeps the game settings between sessions; presentation, debug tools and the UI never touch the file themselves.</summary>
    public interface ISettingsStore
    {
        void Save(GameSettings settings);
    }
}
