namespace Pit.Commands
{
    /// <summary>What a save slot holds.</summary>
    public enum SlotState
    {
        /// <summary>No game: no file, or one without a character, which nothing is lost by replacing.</summary>
        Free,
        Saved,
        /// <summary>A save that can't be read, and neither can its backup.</summary>
        Unreadable,
    }
}
