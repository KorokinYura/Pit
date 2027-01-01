namespace Pit.UI.Windowing
{
    /// <summary>Every window of the game, in steps of 10. Values are only appended: UiConfig stores them.</summary>
    public enum WindowId
    {
        None = 0,
        Inventory = 10,
        Skills = 20,
        Stats = 30,
        Groups = 40,
        Enhancement = 50,
        Stash = 60,
        Shop = 70,
        Quests = 80,
        Forge = 90,
        Tavern = 100,
        Settings = 110,
        /// <summary>Registered only by the dev tools (<see cref="WindowStack.Add"/>); UiConfig has no prefab for it.</summary>
        Debug = 120,
        /// <summary>What an NPC says; a talk opens it (NpcTalks).</summary>
        Npc = 130,
        Wiki = 140,
    }
}
