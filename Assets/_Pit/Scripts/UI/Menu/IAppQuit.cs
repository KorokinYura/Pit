namespace Pit.UI.Menu
{
    /// <summary>Closes the application (in the editor, leaves play mode); implemented in Pit.App, so tests quit nothing.</summary>
    public interface IAppQuit
    {
        void Quit();
    }
}
