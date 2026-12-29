namespace Pit.Save
{
    /// <summary>Where the save text lives.</summary>
    public interface ISaveStore
    {
        /// <summary>Replaces the save; the replaced one is kept as the backup.</summary>
        void Write(string json);

        /// <summary>False when there is no save yet. A missing save with a backup left comes back from the backup.</summary>
        bool TryRead(out string json);

        /// <summary>The backup's text, left where it is; false when there is none.</summary>
        bool TryReadBackup(out string json);

        /// <summary>Keeps a copy of the current save under <paramref name="label"/>, never over an earlier copy.</summary>
        /// <returns>Where the copy is, for the log.</returns>
        string KeepCopy(string label);

        /// <summary>
        /// Moves the current save out of the way under <paramref name="label"/>, never over an earlier file, so the next
        /// write starts a new save.
        /// </summary>
        /// <returns>Where the save went, for the log.</returns>
        string SetAside(string label);

        /// <summary>The same for the backup, which must be there.</summary>
        string SetBackupAside(string label);
    }
}
