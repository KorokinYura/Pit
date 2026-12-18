namespace Pit.DevTools
{
    /// <summary>The game's time scale, so a test of <see cref="GameSpeed"/> leaves the real one alone.</summary>
    public interface ITimeScale
    {
        void Set(float scale);
    }
}
