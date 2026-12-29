using System;
using Pit.Commands;
using Pit.Presentation.Settings;

namespace Pit.UI
{
    /// <summary>The save message's words for a notice (decision 68): the main text and the note under it, in English, with the notice's file names.</summary>
    public sealed class SaveMessageText
    {
        private readonly GameSettings _settings;

        public SaveMessageText(GameSettings settings)
        {
            _settings = settings;
        }

        public string TextOf(SaveNotice notice)
        {
            switch (notice.Kind)
            {
                case SaveNoticeKind.SetAsideBackupLoaded:
                    return $"The save could not be read. It was renamed to {FileName(notice, 0)}, and its backup was loaded instead."
                        + (notice.FileNames.Count > 1 ? $" The backup as it was before its repairs is kept as {FileName(notice, 1)}." : "");
                case SaveNoticeKind.SetAsideNewGame:
                    return $"The save could not be read. It was renamed to {FileName(notice, 0)}."
                        + (notice.FileNames.Count > 1 ? $" Its backup could not be read either; it was renamed to {FileName(notice, 1)}." : " There was no backup.")
                        + " A new game starts.";
                case SaveNoticeKind.Repaired:
                    return $"Parts of the save no longer fit the game and were changed while loading. The save as it was is kept as {FileName(notice, 0)}.";
                case SaveNoticeKind.WriteFailed:
                    string last = notice.HasSave ? "The last save is still on disk." : "This game has no save yet.";
                    if (notice.Exit != SaveNoticeExit.None)
                    {
                        return $"The game could not be saved, so it is still open. {last}";
                    }

                    return $"The game could not be saved. {last} "
                        + (_settings.AutosaveMinutes > 0 ? "The game tries again at the next autosave." : "The game tries again when you leave it.")
                        + " This message won't show again until a game is loaded again.";
                case SaveNoticeKind.NotSaving:
                    if (notice.Warnings.Count == 0)
                    {
                        return "The save could not be read and is left as it is. This game will not be saved.";
                    }

                    // Read and repaired, but its copy as it was could not be kept: the file is left alone.
                    return (notice.FileNames.Count > 0
                            ? $"The save could not be read. It was renamed to {FileName(notice, 0)}, and its backup was loaded instead. Parts of the backup"
                            : "Parts of the save")
                        + " no longer fit the game, and a copy of it as it was could not be kept, so it is left as it is. This game will not be saved.";
                default:
                    // A kind added without its words: a bug, caught by SaveMessageTextTests.
                    throw new ArgumentOutOfRangeException(nameof(notice), notice.Kind, "A save notice kind without its message text.");
            }
        }

        /// <summary>Open folder, or after a failed save on the way out the same way without saving.</summary>
        public string ActionLabelOf(SaveNotice notice)
        {
            switch (notice.Exit)
            {
                case SaveNoticeExit.Quit:
                    return "Quit without saving";
                case SaveNoticeExit.Menu:
                    return "Leave without saving";
                default:
                    return "Open folder";
            }
        }

        /// <summary>OK, or Stay after a failed save on the way out: it closes the message.</summary>
        public string CloseLabelOf(SaveNotice notice)
        {
            return notice.Exit != SaveNoticeExit.None ? "Stay" : "OK";
        }

        /// <summary>The action button's tooltip: the folder it opens, or why it is off; none for a way out.</summary>
        public string ActionTipOf(SaveNotice notice)
        {
            return notice.Exit != SaveNoticeExit.None ? "" : notice.Folder.Length > 0 ? notice.Folder : "No folder to open.";
        }

        /// <summary>The sentence under the main text, in the warning color; empty for none.</summary>
        public string NoteOf(SaveNotice notice)
        {
            switch (notice.Kind)
            {
                case SaveNoticeKind.SetAsideBackupLoaded:
                    return "Progress since the backup was written is lost.";
                case SaveNoticeKind.WriteFailed:
                    return notice.Reason.Length > 0 ? "Reason: " + notice.Reason : "";
                default:
                    return "";
            }
        }

        private string FileName(SaveNotice notice, int index)
        {
            return index < notice.FileNames.Count ? notice.FileNames[index] : "";
        }
    }
}
