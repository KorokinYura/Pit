using System;
using Unity.Profiling;

namespace Pit.Tests.PlayMode
{
    /// <summary>How long the first run of a main thread marker takes while this lives: for work done once, before any set of frames.</summary>
    public sealed class FirstMarkerRun : IDisposable
    {
        private ProfilerRecorder _recorder;

        public FirstMarkerRun(string name)
        {
            // Made here too, as the code with the marker may not have run yet; a name has one marker. Every run a sample of its
            // own, not summed per frame, so with room for one the first stays.
            _recorder = ProfilerRecorder.StartNew(new ProfilerMarker(name), 1, ProfilerRecorderOptions.CollectOnlyOnCurrentThread);
        }

        /// <summary>Null when the marker did not run.</summary>
        public double? Ms => _recorder.Count > 0 ? _recorder.GetSample(0).Value / 1e6 : null;

        public void Dispose()
        {
            _recorder.Dispose();
        }
    }
}
