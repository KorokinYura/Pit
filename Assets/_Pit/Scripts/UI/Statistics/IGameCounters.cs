namespace Pit.UI.Statistics
{
    /// <summary>What the engine measures of the game, only between <see cref="Start"/> and <see cref="Stop"/>. A reading the platform doesn't give is 0. A frame's times come about four frames late.</summary>
    public interface IGameCounters
    {
        void Start();

        void Stop();

        /// <summary>The processor's work on the last measured frame, in milliseconds: the longer of the main and the render thread, without their waits.</summary>
        double ProcessorMs { get; }

        /// <summary>The graphics card's work on the last measured frame, in milliseconds.</summary>
        double GraphicsCardMs { get; }

        /// <summary>The memory the game holds, in bytes.</summary>
        long MemoryBytes { get; }
    }
}
