using Pit.Sim.Items;

namespace Pit.Sim.Quests
{
    /// <summary>
    /// The words of a quest order's refusal, said by the quest systems and compared by the quests window, which shows only
    /// these. A Burst system assigns one to a FixedString (never <c>new FixedString…(…)</c>, BC1016).
    /// </summary>
    public struct QuestRefusals
    {
        /// <summary>QuestTake.Unknown.</summary>
        public const string Unknown = "Unknown quest.";
        /// <summary>QuestTake.Taken.</summary>
        public const string Taken = "The quest is already taken.";
        /// <summary>QuestTake.Completed: a one-time quest.</summary>
        public const string Completed = "The quest is already completed.";
        /// <summary>QuestTake.Retired.</summary>
        public const string Retired = "The quest is no longer given.";
        /// <summary>QuestTake.NeedsQuest: its required quest is not completed yet.</summary>
        public const string NeedsQuest = "The quest needs another quest completed first.";
        /// <summary>QuestTake.NeedsLevel: no character has the level it asks for.</summary>
        public const string NeedsLevel = "The quest needs a higher level.";
        /// <summary>QuestTake.LogFull: SimConfig.MaxActiveQuests are taken.</summary>
        public const string LogFull = "The quest log is full.";
        /// <summary>A claim or an abandon of a quest that is not in the quest log.</summary>
        public const string NotTaken = "The quest is not taken.";
        /// <summary>An abandon of a quest of the training.</summary>
        public const string Training = "The training can't be abandoned.";
        /// <summary>A claim before every objective is met.</summary>
        public const string NotFinished = "The quest is not finished.";
        /// <summary>A claim whose reward items don't fit the stash, the slots the brought items free counted as free.</summary>
        public const string StashFull = ItemRefusals.StashFull;
        /// <summary>A take or a claim of a quest an NPC gives, by nobody alive beside that NPC.</summary>
        public const string FarFromGiver = "Walk up to who gives the quest first.";
        /// <summary>A claim at an NPC whose reward items don't all fit the character's bag.</summary>
        public const string BagFull = "The bag is full. Unload it to the stash first.";
    }
}
