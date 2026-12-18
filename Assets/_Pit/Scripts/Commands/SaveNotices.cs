using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace Pit.Commands
{
    /// <summary>
    /// The save messages waiting for the player, in the order they were posted: the save session posts (Pit.App), the UI
    /// takes them one at a time and shows each (Pit.UI). Here, beside <see cref="LoadStatus"/>, since neither of those
    /// sees the other.
    /// </summary>
    public sealed class SaveNotices
    {
        private readonly Queue<SaveNotice> _waiting = new Queue<SaveNotice>();

        /// <summary>A notice waits to be shown.</summary>
        public bool IsPending => _waiting.Count > 0;

        public void Post(SaveNotice notice)
        {
            _waiting.Enqueue(notice);
        }

        /// <summary>The oldest waiting notice, taken off the queue; false when none waits.</summary>
        public bool TryTake([MaybeNullWhen(false)] out SaveNotice notice)
        {
            return _waiting.TryDequeue(out notice);
        }
    }
}
