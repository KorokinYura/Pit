using System.Collections.Generic;
using Pit.UI.Menu;

namespace Pit.Tests.Support
{
    /// <summary>A flow that loads nothing: it writes down which slots were asked for, oldest first.</summary>
    public sealed class RecordingGameFlow : IGameFlow
    {
        private readonly List<int> _continued = new List<int>();
        private readonly List<int> _started = new List<int>();

        public IReadOnlyList<int> Continued => _continued;

        public IReadOnlyList<int> Started => _started;

        public int Leaves { get; private set; }

        /// <summary>The scenes still change: nothing asked for starts, nor is written down.</summary>
        public bool IsBusy { get; set; }

        public bool Continue(int slot)
        {
            if (!IsBusy)
            {
                _continued.Add(slot);
            }

            return !IsBusy;
        }

        public bool StartNew(int slot)
        {
            if (!IsBusy)
            {
                _started.Add(slot);
            }

            return !IsBusy;
        }

        public bool LeaveToMenu()
        {
            Leaves += IsBusy ? 0 : 1;
            return !IsBusy;
        }
    }
}
