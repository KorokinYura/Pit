using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Pit.Commands;
using Pit.Save;
using Pit.Save.Records;
using Pit.Sim.Content;
using Pit.UI.Menu;

namespace Pit.App
{
    /// <summary>
    /// The save slots, a save file and its backup each. Reading one for the menu only looks: a broken save stays where it is
    /// until it is loaded or replaced (<see cref="SaveSession"/>).
    /// </summary>
    public sealed class SaveSlots : ISaveSlots
    {
        public const int Count = 5;

        private readonly SaveLocation _location;
        private readonly string _directory;
        private readonly SaveSerializer _serializer;

        public SaveSlots(SaveLocation location, string directory, SaveSerializer serializer)
        {
            _location = location;
            _directory = directory;
            _serializer = serializer;
        }

        /// <summary>The slot's save file; its backup has FileSaveStore's ending.</summary>
        public string PathOf(int slot)
        {
            return _location.SaveFile(_directory, slot);
        }

        public IReadOnlyList<SlotSummary> ReadAll()
        {
            return Enumerable.Range(1, Count).Select(Read).ToArray();
        }

        /// <summary>What the slot's save holds, or its backup when the save is missing or can't be read, as a load would take it. A save without a character counts as none.</summary>
        public SlotSummary Read(int slot)
        {
            string path = PathOf(slot);
            string backup = path + FileSaveStore.BackupEnding;
            bool isBroken = false;
            bool isEmpty = false;
            foreach (string file in new[] { path, backup })
            {
                if (!File.Exists(file))
                {
                    continue;
                }

                if (!TryRead(file, out var first, out var date))
                {
                    isBroken = !isEmpty;
                    continue;
                }

                if (first != null)
                {
                    return new SlotSummary(slot, SlotState.Saved, first.Name, new ContentId(first.ClassId), first.Level, date);
                }

                // An older version wrote a save without a character when the game closed before the first hire. Its backup may
                // have one, which a load then takes (SaveService).
                isEmpty = true;
            }

            return new SlotSummary(slot, isBroken ? SlotState.Unreadable : SlotState.Free);
        }

        public SlotSummary? Newest(IReadOnlyList<SlotSummary> slots)
        {
            return slots.Where(slot => slot.State == SlotState.Saved).OrderByDescending(slot => slot.Date).FirstOrDefault();
        }

        /// <param name="first">The character hired first; null when the save has none.</param>
        private bool TryRead(string file, out CharacterRecord? first, out DateTime date)
        {
            first = null;
            date = default;
            try
            {
                date = File.GetLastWriteTimeUtc(file);
                first = _serializer.Deserialize(File.ReadAllText(file)).Characters.Where(character => character != null).OrderBy(character => character.Id).FirstOrDefault();
                return true;
            }
            catch (Exception exception) when (exception is FormatException || exception is NotSupportedException || exception is IOException || exception is UnauthorizedAccessException)
            {
                return false;
            }
        }
    }
}
