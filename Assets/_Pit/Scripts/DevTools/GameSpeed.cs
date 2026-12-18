using System;

namespace Pit.DevTools
{
    /// <summary>
    /// How many times faster than real time the game runs: more fixed ticks a second, each as long as before. x1 when the
    /// session starts, never saved, and kept while the Debug window is closed. The time scale is written once, at a
    /// choice, never every frame, so whatever else sets it (a test, the editor) is left alone; once more when its scope
    /// ends at another speed than x1, since the next one starts at x1.
    /// </summary>
    public sealed class GameSpeed : IDisposable
    {
        private const int RealTime = 1;

        private readonly ITimeScale _time;

        public GameSpeed(ITimeScale time)
        {
            _time = time;
        }

        public int Chosen { get; private set; } = RealTime;

        public void Choose(int speed)
        {
            Chosen = speed;
            _time.Set(speed);
        }

        public void Dispose()
        {
            if (Chosen != RealTime)
            {
                Choose(RealTime);
            }
        }
    }
}
