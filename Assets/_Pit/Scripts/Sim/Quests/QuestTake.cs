namespace Pit.Sim.Quests
{
    /// <summary>QuestTakeRule's answer, in the order it checks, then TakeQuestSystem's own; each refusal has its words in QuestRefusals.</summary>
    public enum QuestTake
    {
        Allowed = 0,
        /// <summary>The content has no such quest.</summary>
        Unknown = 10,
        /// <summary>It is in the quest log already.</summary>
        Taken = 20,
        /// <summary>A one-time quest completed before.</summary>
        Completed = 30,
        /// <summary>No longer given (QuestBlob.IsRetired), and not the next of a retired chain begun before.</summary>
        Retired = 35,
        /// <summary>Its required quest is not completed yet.</summary>
        NeedsQuest = 40,
        /// <summary>None of the player's characters has its level (QuestBlob.RequiredLevel).</summary>
        NeedsLevel = 45,
        /// <summary>SimConfig.MaxActiveQuests are taken.</summary>
        LogFull = 50,
        /// <summary>Its giver is not beside the character (QuestGivers); QuestTakeRule never says it, so the quests window lists the quest.</summary>
        FarFromGiver = 60,
    }
}
