namespace Pit.UI.Windowing
{
    public enum WindowKind
    {
        /// <summary>Belongs to one character; several open at once.</summary>
        Character = 0,
        /// <summary>Belongs to no character; one open at a time.</summary>
        Global = 10,
        /// <summary>
        /// Belongs to no character and stands beside any other window: one per id, opening it closes nothing and no
        /// global window closes it (the quests window, decision 32).
        /// </summary>
        Free = 20,
    }
}
