using System;
using Pit.Sim.Content;
using Pit.UI.Common;

namespace Pit.UI.Wiki
{
    /// <summary>A line of a page, on its prefab: a name, and for some a value.</summary>
    public sealed class WikiLineView : ValueLineView
    {
        private UiConfig _config = null!;

        /// <summary>Once, when the view is made.</summary>
        /// <param name="clicked">Takes the entry a clicked name leads to, and its tab.</param>
        public void Attach(UiConfig config, Tooltip tooltip, Action<ContentId, WikiTab> clicked)
        {
            _config = config;
            AttachName(config, tooltip, clicked);
        }

        public void ShowLink(string name, ContentId target, WikiTab tab, string value = "")
        {
            DrawLink(name, target, tab, value, _config.DigitColor);
        }

        public void ShowPlain(string name)
        {
            DrawPlain(name);
        }

        /// <summary>Words that say there is nothing.</summary>
        public void ShowMuted(string words)
        {
            DrawMuted(words, "");
        }

        /// <param name="value">What stands for its value; empty for a line without one.</param>
        public void ShowClosed(string value)
        {
            DrawMuted(WikiEntry.ClosedName, value);
        }
    }
}
