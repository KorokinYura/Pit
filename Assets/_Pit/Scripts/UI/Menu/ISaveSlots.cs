using System.Collections.Generic;
using Pit.Commands;

namespace Pit.UI.Menu
{
    /// <summary>The save slots as the menu shows them; implemented in Pit.App, which knows the files.</summary>
    public interface ISaveSlots
    {
        /// <summary>Every slot, the first first. It reads the files, so once an opening of the menu.</summary>
        IReadOnlyList<SlotSummary> ReadAll();

        /// <summary>The slot played last, which Continue loads; null when none has a save.</summary>
        SlotSummary? Newest(IReadOnlyList<SlotSummary> slots);
    }
}
