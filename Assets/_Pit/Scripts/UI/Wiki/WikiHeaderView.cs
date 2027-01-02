using TMPro;
using UnityEngine;

namespace Pit.UI.Wiki
{
    /// <summary>The header over a part of a page, on its prefab: its name, and what the part's right side says.</summary>
    public sealed class WikiHeaderView : MonoBehaviour
    {
        public TMP_Text Label = null!;
        public TMP_Text Right = null!;

        /// <summary>Once, when the view is made.</summary>
        public void Attach(UiConfig config)
        {
            Label.color = config.HotkeyColor;
            Right.color = config.HotkeyColor;
        }

        public void Show(string label, string right)
        {
            Label.SetText(label);
            Right.SetText(right);
        }
    }
}
