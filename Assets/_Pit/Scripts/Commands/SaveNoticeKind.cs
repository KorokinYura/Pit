namespace Pit.Commands
{
    /// <summary>What a save message tells the player (decision 67); values only appended.</summary>
    public enum SaveNoticeKind
    {
        /// <summary>The save could not be read: it was set aside and its backup loaded.</summary>
        SetAsideBackupLoaded = 0,
        /// <summary>The save could not be read: it was set aside, and with no readable backup a new game starts.</summary>
        SetAsideNewGame = 1,
        /// <summary>The load changed parts of the save; the save as it was is kept as a copy.</summary>
        Repaired = 2,
        /// <summary>A save could not be written; the last one, if any, is still on disk.</summary>
        WriteFailed = 3,
        /// <summary>The save was left unread (or a repaired one could not be copied): this game is never saved.</summary>
        NotSaving = 4,
    }
}
