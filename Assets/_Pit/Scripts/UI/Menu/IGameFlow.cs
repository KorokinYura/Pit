namespace Pit.UI.Menu
{
    /// <summary>From the main menu into a game and back; implemented in Pit.App, which holds the scenes and the world. Each says whether it started: not while the scenes still change.</summary>
    public interface IGameFlow
    {
        /// <summary>Loads a slot's save.</summary>
        bool Continue(int slot);

        /// <summary>Starts a new game in a slot; what the slot holds stays until the new game's first save.</summary>
        bool StartNew(int slot);

        /// <summary>Back to the menu as the game stands: whoever asks has saved it (<see cref="Settings.IGameExit"/>).</summary>
        bool LeaveToMenu();
    }
}
