namespace Pit.UI.Windowing
{
    /// <summary>
    /// A window with tabs that a building or the game opens on one of them, also when it was open on another: the quests
    /// window on Available (the quest board), the tavern window on Hire (the tavern, a new game). Whoever opens it asks for
    /// this instead of casting to the window's controller.
    /// </summary>
    public interface IOpensOnTab
    {
        /// <summary>Shows the tab it opens on.</summary>
        void ShowOpeningTab();
    }
}
