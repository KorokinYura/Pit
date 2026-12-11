namespace Pit.Presentation.Input
{
    /// <summary>
    /// A UI outside the EventSystem's text fields that can have the keyboard (the debug panel's UI Toolkit number
    /// fields). Added to <see cref="Controls"/>, so the game's keys don't fire while the player types there.
    /// </summary>
    public interface IKeyboardTaker
    {
        bool HasKeyboard { get; }

        /// <summary>Gives the keyboard back, as Esc does.</summary>
        void Release();
    }
}
