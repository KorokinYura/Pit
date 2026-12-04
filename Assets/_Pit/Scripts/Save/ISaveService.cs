namespace Pit.Save
{
    /// <summary>Saves the simulation world's player state and loads it back.</summary>
    public interface ISaveService
    {
        void Save();

        /// <summary>Loads the save into the world; null when there is no save yet.</summary>
        /// <exception cref="System.FormatException">The save can't be read.</exception>
        /// <exception cref="System.NotSupportedException">The save was written by a newer version of the game.</exception>
        SaveLoadReport? Load();

        /// <summary>
        /// Keeps a copy of the save as it is on disk, for a load that had to leave something out or change it (its report
        /// has warnings): the next save writes the repaired state over the file.
        /// </summary>
        /// <returns>Where the copy is, for the player and the log.</returns>
        string KeepUnrepairedCopy();

        /// <summary>Moves a save that could not be loaded out of the way, so saving can go on without losing it.</summary>
        /// <returns>Where the save went, for the player and the log.</returns>
        string SetAsideUnreadable();
    }
}
