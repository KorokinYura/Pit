using System.Collections.Generic;
using Pit.Presentation.Input;

namespace Pit.DevTools
{
    /// <summary>
    /// The newest reasons a command was refused for, from the presentation's shared read (<see cref="Rejections"/>), without
    /// what the UI said of an action it never sent. A rejection lives one tick, so of a frame that ran several (a faster
    /// game) only the last one's are seen.
    /// </summary>
    public sealed class RejectionLog
    {
        private readonly Rejections _rejections;
        private readonly DevToolsConfig _config;
        private readonly List<string> _lines = new List<string>();

        public RejectionLog(Rejections rejections, DevToolsConfig config)
        {
            _rejections = rejections;
            _config = config;
        }

        /// <summary>The newest first, at most <see cref="DevToolsConfig.RejectionCount"/>.</summary>
        public IReadOnlyList<string> Lines => _lines;

        /// <summary>That of the last read taken: changes when <see cref="Lines"/> do; 0 before the first.</summary>
        public uint Version { get; private set; }

        /// <summary>Every frame, whether the Debug window is open or not: takes the reasons read since the last call.</summary>
        public void Collect()
        {
            if (_rejections.TickVersion == Version)
            {
                return;
            }

            Version = _rejections.TickVersion;
            foreach (string reason in _rejections.TickReasons)
            {
                _lines.Insert(0, reason);
            }

            if (_lines.Count > _config.RejectionCount)
            {
                _lines.RemoveRange(_config.RejectionCount, _lines.Count - _config.RejectionCount);
            }
        }
    }
}
