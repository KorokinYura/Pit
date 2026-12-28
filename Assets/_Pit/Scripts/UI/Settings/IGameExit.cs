namespace Pit.UI.Settings
{
    /// <summary>How the settings window and the save message leave the game; implemented where the save lives (Pit.App), so tests register one that leaves nothing.</summary>
    public interface IGameExit
    {
        /// <summary>Saves, then quits; a save that fails keeps the game open.</summary>
        void SaveAndQuit();

        /// <summary>Quits with the quit's save turned off.</summary>
        void QuitWithoutSaving();

        /// <summary>Saves, then goes to the main menu; a save that fails keeps the game open.</summary>
        void SaveAndLeave();

        /// <summary>Goes to the main menu; nothing is saved from now on.</summary>
        void LeaveWithoutSaving();
    }
}
