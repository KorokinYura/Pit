namespace Pit.Sim.Quests
{
    /// <summary>QuestTakeRule's answer, in the order it checks; each refusal has its words in QuestRefusals.</summary>
    public enum QuestTake
    {
        Allowed = 0,
        /// <summary>The content has no such quest.</summary>
        Unknown = 10,
        /// <summary>It is in the quest log already.</summary>
        Taken = 20,
        /// <summary>A one-time quest completed before.</summary>
        Completed = 30,
        /// <summary>Its required quest is not completed yet.</summary>
        NeedsQuest = 40,
        /// <summary>SimConfig.MaxActiveQuests are taken.</summary>
        LogFull = 50,
    }
}
