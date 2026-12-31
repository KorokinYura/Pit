using System.Collections.Generic;

namespace Pit.Presentation.Roster
{
    /// <summary>
    /// The quests window's and the group panel's read of the quest log: every quest the catalog and the content have, in
    /// the catalog's order, and one row list per tab. Filled in place by QuestsReader; its lists are kept and refilled.
    /// </summary>
    public sealed class QuestsSnapshot
    {
        internal readonly List<QuestFacts> QuestList = new List<QuestFacts>();
        internal readonly List<QuestRow> TakenRows = new List<QuestRow>();
        internal readonly List<QuestRow> AvailableRows = new List<QuestRow>();
        internal readonly List<QuestRow> CompletedRows = new List<QuestRow>();

        /// <summary>In the catalog's order; a row's <see cref="QuestRow.Quest"/> indexes it.</summary>
        public IReadOnlyList<QuestFacts> Quests => QuestList;

        /// <summary>The quests in the log, in the catalog's order: Taken, or Ready to claim.</summary>
        public IReadOnlyList<QuestRow> Taken => TakenRows;

        /// <summary>
        /// The quests in the catalog's order that QuestTakeRule allows now (Takeable) or once the log has room (LogFull), then, in that
        /// order too, those that wait for a character of their level (NeedsLevel).
        /// </summary>
        public IReadOnlyList<QuestRow> Available => AvailableRows;

        /// <summary>The quests completed at least once, newest first completion first.</summary>
        public IReadOnlyList<QuestRow> Completed => CompletedRows;

        /// <summary>The quests in the log, the ones the content no longer has among them, as the log's limit counts them.</summary>
        public int TakenCount { get; internal set; }

        /// <summary>SimConfig.MaxActiveQuests.</summary>
        public int MaxActive { get; internal set; }

        /// <summary>Whether a taken quest is ready to claim (the group panel's Quests button's mark).</summary>
        public bool AnyReady { get; internal set; }
    }
}
