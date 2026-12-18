namespace Pit.App
{
    /// <summary>Leaves the game (in the editor, play mode); a seam, so the exit's tests quit nothing.</summary>
    public interface IAppQuit
    {
        void Quit();
    }
}
