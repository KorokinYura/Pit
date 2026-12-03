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
    }
}
