using System;
using Unity.Profiling;

namespace Pit.UI.Statistics
{
    /// <summary>
    /// The engine's own counters, through recorders that exist only while started. Unity measures frame times while a
    /// recorder is attached, in release players too and without the player setting Frame Timing Stats, which would measure
    /// all the time (FrameTimingManager's page of the scripting reference). Times come in nanoseconds, four frames late.
    /// </summary>
    public sealed class ProfilerCounters : IGameCounters, IDisposable
    {
        public const string MainThread = "CPU Main Thread Frame Time";
        public const string RenderThread = "CPU Render Thread Frame Time";
        public const string GraphicsCard = "GPU Frame Time";
        public const string Memory = "System Used Memory";
        private const double MsPerNanosecond = 1e-6;

        private ProfilerRecorder _mainThread;
        private ProfilerRecorder _renderThread;
        private ProfilerRecorder _graphicsCard;
        private ProfilerRecorder _memory;

        public double ProcessorMs => Math.Max(Last(_mainThread), Last(_renderThread)) * MsPerNanosecond;

        public double GraphicsCardMs => Last(_graphicsCard) * MsPerNanosecond;

        public long MemoryBytes => Last(_memory);

        public void Start()
        {
            Stop();
            _mainThread = Record(MainThread);
            _renderThread = Record(RenderThread);
            _graphicsCard = Record(GraphicsCard);
            _memory = Record(Memory);
        }

        public void Stop()
        {
            _mainThread.Dispose();
            _renderThread.Dispose();
            _graphicsCard.Dispose();
            _memory.Dispose();
        }

        public void Dispose()
        {
            Stop();
        }

        /// <summary>By name alone: Unity's pages disagree on the frame times' category.</summary>
        private ProfilerRecorder Record(string name)
        {
            return new ProfilerRecorder(name, 1, ProfilerRecorderOptions.Default | ProfilerRecorderOptions.StartImmediately);
        }

        private long Last(ProfilerRecorder recorder)
        {
            return recorder.Valid ? recorder.LastValue : 0L;
        }
    }
}
