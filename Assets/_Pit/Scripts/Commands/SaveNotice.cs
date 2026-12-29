using System;
using System.Collections.Generic;

namespace Pit.Commands
{
    /// <summary>One save message for the player, posted by the save session to <see cref="SaveNotices"/> (decision 67).</summary>
    public sealed class SaveNotice
    {
        public SaveNotice(SaveNoticeKind kind, string folder, IReadOnlyList<string>? fileNames = null, IReadOnlyList<string>? warnings = null, string reason = "", SaveNoticeExit exit = SaveNoticeExit.None, bool hasSave = true)
        {
            Kind = kind;
            Folder = folder;
            FileNames = fileNames ?? Array.Empty<string>();
            Warnings = warnings ?? Array.Empty<string>();
            Reason = reason;
            Exit = exit;
            HasSave = hasSave;
        }

        public SaveNoticeKind Kind { get; }

        /// <summary>The save's folder, which Open folder opens; empty for none.</summary>
        public string Folder { get; }

        /// <summary>The files the load made, as they apply and in this order: the set-aside save, a set-aside backup, the before-repair copy.</summary>
        public IReadOnlyList<string> FileNames { get; }

        /// <summary>What the load changed, one line each (the backup's own repairs after a set-aside save).</summary>
        public IReadOnlyList<string> Warnings { get; }

        /// <summary>Why a save failed (the exception's message); empty for the other kinds.</summary>
        public string Reason { get; }

        /// <summary>The way out whose save failed: the game stayed open, and the message offers that way without saving, and Stay.</summary>
        public SaveNoticeExit Exit { get; }

        /// <summary>For a failed save: an earlier save of this game is on disk; a new game has none before its first.</summary>
        public bool HasSave { get; }
    }
}
