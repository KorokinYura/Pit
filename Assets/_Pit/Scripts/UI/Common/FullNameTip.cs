using TMPro;
using UnityEngine;

namespace Pit.UI.Common
{
    /// <summary>While the pointer is over it, shows a name that doesn't fit its place in full, in the tooltip.</summary>
    public sealed class FullNameTip : PointerTip
    {
        public TMP_Text Name = null!;

        /// <summary>Once, before it is shown.</summary>
        /// <param name="beside">The rect the tooltip stands right of; null for over this one.</param>
        public void Attach(Tooltip tooltip, RectTransform? beside = null)
        {
            Wire(tooltip, beside);
        }

        protected override bool TryDescribe(out string name, out string description)
        {
            name = Name.text;
            description = "";
            return Name.preferredWidth > Name.rectTransform.rect.width;
        }
    }
}
