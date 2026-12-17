using System.Text;
using Pit.UI.Common;
using TMPro;
using UnityEngine;

namespace Pit.UI.Quests
{
    /// <summary>
    /// One objective line of the quests window's details, on its prefab: cut with an ellipsis, the whole line in its
    /// tooltip with what the objective counts; in the success color once met by the shown progress.
    /// </summary>
    public sealed class ObjectiveLineView : MonoBehaviour
    {
        public TMP_Text Text = null!;
        public FullNameTip Tip = null!;

        // What the text shows, so an unchanged line is not written again.
        private readonly StringBuilder _shown = new StringBuilder(64);

        /// <summary>Once, when the view is made.</summary>
        public void Attach(Tooltip tooltip)
        {
            Tip.Attach(tooltip);
        }

        /// <param name="hint">What the objective counts, under the line in its tooltip; "" for nothing.</param>
        public void Show(StringBuilder line, Color color, string hint)
        {
            if (!line.Equals(_shown))
            {
                _shown.Clear().Append(line);
                Text.SetText(line);
            }

            if (Text.color != color)
            {
                Text.color = color;
            }

            Tip.Hint = hint;
        }
    }
}
