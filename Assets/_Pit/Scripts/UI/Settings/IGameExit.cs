namespace Pit.UI.Settings
{
    /// <summary>How the settings window leaves the game; implemented where the save lives (Pit.App), so tests register one that quits nothing.</summary>
    public interface IGameExit
    {
        /// <summary>Saves, then quits; a save that fails keeps the game open.</summary>
        void SaveAndQuit();

        /// <summary>Quits with the quit's save turned off.</summary>
        void QuitWithoutSaving();
    }
}
