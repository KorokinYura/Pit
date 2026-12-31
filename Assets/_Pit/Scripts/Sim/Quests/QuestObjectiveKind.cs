namespace Pit.Sim.Quests
{
    /// <summary>What a quest objective asks for; the quest assets store the values, so they never change.</summary>
    public enum QuestObjectiveKind
    {
        /// <summary>Kill an enemy Count times, in one location or anywhere.</summary>
        Kill = 0,
        /// <summary>Have Count of an item in the stash; they are taken when the quest is claimed.</summary>
        BringItems = 10,
        /// <summary>Any hired character reaches level Count.</summary>
        ReachLevel = 20,
        /// <summary>Talk to an NPC while the quest is taken.</summary>
        TalkTo = 30,
        /// <summary>Characters hit an enemy Count times; damage over time is no hit.</summary>
        HitEnemy = 40,
        /// <summary>Any hired character wears an item now.</summary>
        WearItem = 50,
        /// <summary>Any hired character knows a skill its class doesn't have from the hire.</summary>
        LearnSkill = 60,
        /// <summary>A character on autobattle hits an enemy.</summary>
        Autobattle = 70,
        /// <summary>Run recipes that take an item, Count times while the quest is taken.</summary>
        Craft = 80,
        /// <summary>The player has Count characters now, wherever they are.</summary>
        Hire = 90,
        /// <summary>Count living members of one group stood in a location at once while the quest is taken.</summary>
        Visit = 100,
    }
}
