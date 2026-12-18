namespace Pit.Presentation.Settings
{
    /// <summary>
    /// The game settings as a new player has them, built before the file is read: what Reset to defaults returns to. A
    /// type of its own, so the container tells it from the live <see cref="GameSettings"/>.
    /// </summary>
    public sealed class SettingsDefaults
    {
        public SettingsDefaults(GameSettings settings)
        {
            Settings = settings;
        }

        /// <summary>Read-only by contract: copy from it, never write to it.</summary>
        public GameSettings Settings { get; }
    }
}
