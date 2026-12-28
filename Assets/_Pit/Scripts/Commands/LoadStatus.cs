namespace Pit.Commands
{
    /// <summary>
    /// How the session's load of the save went, for those that wait for it outside the save's assembly (a new game's
    /// creation screen): set once by the save session when it lets the held commands through (<see cref="CommandHold"/>), read
    /// by everyone else. Without a save session (tests, tools) it never finishes.
    /// </summary>
    public sealed class LoadStatus
    {
        /// <summary>The load ran, whatever its outcome; player commands no longer wait for it.</summary>
        public bool IsDone { get; private set; }

        /// <summary>
        /// The session writes the save (on quit and autosave): false before the load, after a failed one, and when a repaired
        /// save could not be copied first. The settings window's ways out don't speak of saving while it is false.
        /// </summary>
        public bool CanSave { get; private set; }

        /// <summary>Once, by the save session, as it releases the held commands.</summary>
        public void Finish(bool canSave)
        {
            IsDone = true;
            CanSave = canSave;
        }
    }
}
