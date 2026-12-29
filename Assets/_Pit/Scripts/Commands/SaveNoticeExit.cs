namespace Pit.Commands
{
    /// <summary>What the player was doing when a save failed: the message offers to do it without saving.</summary>
    public enum SaveNoticeExit
    {
        /// <summary>Playing on: the message only tells.</summary>
        None,
        /// <summary>Save and quit.</summary>
        Quit,
        /// <summary>Save and leave to menu.</summary>
        Menu,
    }
}
