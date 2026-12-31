namespace Pit.Presentation.Roster
{
    /// <summary>A quest row's state in its tab of the quests window.</summary>
    public enum QuestState
    {
        None = 0,
        /// <summary>Taken: in progress.</summary>
        Taken = 10,
        /// <summary>Taken: every objective met by the shown progress, so it can be claimed.</summary>
        Ready = 20,
        /// <summary>Available: QuestTakeRule allows it now.</summary>
        Takeable = 30,
        /// <summary>Available: it could be taken once a quest leaves the full log.</summary>
        LogFull = 40,
        /// <summary>Available: it could be taken once a character has the level it asks for (QuestFacts.RequiredLevel).</summary>
        NeedsLevel = 45,
        /// <summary>Completed at least once.</summary>
        Completed = 50,
    }
}
