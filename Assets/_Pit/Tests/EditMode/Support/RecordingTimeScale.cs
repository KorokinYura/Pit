using System.Collections.Generic;
using Pit.DevTools;

namespace Pit.Tests.Support
{
    /// <summary>A time scale that only remembers what was written to it, in order.</summary>
    public sealed class RecordingTimeScale : ITimeScale
    {
        private readonly List<float> _written = new List<float>();

        public float[] Written => _written.ToArray();

        public void Set(float scale)
        {
            _written.Add(scale);
        }
    }
}
