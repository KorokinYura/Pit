namespace Pit.App
{
    /// <summary>Goes between the scenes of the menu and the game; a seam, so tests of <see cref="GameFlow"/> load nothing.</summary>
    public interface ISceneSwap
    {
        /// <summary>From the call until the scene asked for is loaded.</summary>
        bool IsRunning { get; }

        void ToGame();

        /// <summary>To the menu, with a new world in place of the one the game was played in.</summary>
        void ToMenu();
    }
}
