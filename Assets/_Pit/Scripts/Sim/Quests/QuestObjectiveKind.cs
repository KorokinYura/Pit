namespace Pit.Sim.Quests
{
    /// <summary>What a quest objective asks for; values are stored in saves, so they never change.</summary>
    public enum QuestObjectiveKind
    {
        /// <summary>Kill an enemy Count times, in one location or anywhere.</summary>
        Kill = 0,
        /// <summary>Have Count of an item in the stash; they are taken when the quest is claimed.</summary>
        BringItems = 10,
        /// <summary>Any hired character reaches level Count.</summary>
        ReachLevel = 20,
    }
}
