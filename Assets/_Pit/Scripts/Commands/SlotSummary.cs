using System;
using Pit.Sim.Content;

namespace Pit.Commands
{
    /// <summary>What the main menu shows of a save slot; the name, the class and the level are the first character's.</summary>
    public sealed class SlotSummary
    {
        public SlotSummary(int slot, SlotState state, string name = "", ContentId classId = default, int level = 0, DateTime date = default)
        {
            Slot = slot;
            State = state;
            Name = name;
            ClassId = classId;
            Level = level;
            Date = date;
        }

        /// <summary>From 1.</summary>
        public int Slot { get; }

        public SlotState State { get; }

        public string Name { get; }

        public ContentId ClassId { get; }

        public int Level { get; }

        /// <summary>When the save was written, in UTC, so that saves compare whatever the clock's zone does.</summary>
        public DateTime Date { get; }
    }
}
