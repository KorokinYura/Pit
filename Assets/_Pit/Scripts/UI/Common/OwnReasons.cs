using System;
using System.Collections.Generic;

namespace Pit.UI.Common
{
    /// <summary>
    /// The words a window's own system refuses with (decision 38's pattern): the newest tick's <c>Rejections</c> hold every
    /// command's, and a window says only its own. Each feature makes one with its words (the quests', the craft's, the
    /// dismantle deal's).
    /// </summary>
    public sealed class OwnReasons
    {
        private readonly string[] _words;

        public OwnReasons(params string[] words)
        {
            _words = words;
        }

        public bool Has(string reason)
        {
            for (int i = 0; i < _words.Length; i++)
            {
                if (string.Equals(reason, _words[i], StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The newest of its words among the reasons; null for none (another order's only).</summary>
        public string? NewestIn(IReadOnlyList<string> reasons)
        {
            for (int i = reasons.Count - 1; i >= 0; i--)
            {
                if (Has(reasons[i]))
                {
                    return reasons[i];
                }
            }

            return null;
        }
    }
}
