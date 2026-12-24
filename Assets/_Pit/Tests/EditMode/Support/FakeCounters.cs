using Pit.UI.Statistics;

namespace Pit.Tests.Support
{
    /// <summary>The engine's counters with the readings a test sets; it counts what is asked of it.</summary>
    public sealed class FakeCounters : IGameCounters
    {
        private double _processorMs;

        public int Starts { get; private set; }

        public bool IsRunning { get; private set; }

        /// <summary>How often a frame's times were read.</summary>
        public int Reads { get; private set; }

        public double ProcessorMs
        {
            get
            {
                Reads++;
                return _processorMs;
            }
            set => _processorMs = value;
        }

        public double GraphicsCardMs { get; set; }

        public long MemoryBytes { get; set; }

        public void Start()
        {
            Starts++;
            IsRunning = true;
        }

        public void Stop()
        {
            IsRunning = false;
        }
    }
}
