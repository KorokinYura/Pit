using Pit.UI.Windowing;
using TMPro;
using UnityEngine;

namespace Pit.UI.Common
{
    /// <summary>One line of a message's list (a save's warnings), on its prefab: cut with an ellipsis, the whole line in its tooltip.</summary>
    public sealed class MessageLine : MonoBehaviour, IViewReset
    {
        public TMP_Text Text = null!;
        public FullNameTip Tip = null!;

        // What the text shows, so an unchanged line is not written again; null for nothing.
        private string? _shown;

        /// <summary>Once, when the dialog is made.</summary>
        public void Attach(Tooltip tooltip)
        {
            Tip.Attach(tooltip);
        }

        public void Show(string line)
        {
            if (ReferenceEquals(line, _shown))
            {
                return;
            }

            _shown = line;
            Text.SetText(line);
            Tip.Refresh();
        }

        public void Forget()
        {
            _shown = null;
        }
    }
}
