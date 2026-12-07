namespace Pit.Presentation.Settings
{
    /// <summary>Keeps the display settings between sessions; presentation and debug tools never touch the file themselves.</summary>
    public interface ISettingsStore
    {
        void Save(DisplaySettings settings);
    }
}
