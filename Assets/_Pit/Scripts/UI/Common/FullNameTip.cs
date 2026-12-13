using System.Text;
using TMPro;
using UnityEngine;

namespace Pit.UI.Common
{
    /// <summary>While the pointer is over it, shows a name that doesn't fit its place in full, in the tooltip.</summary>
    public sealed class FullNameTip : PointerTip
    {
        public TMP_Text Name = null!;

        /// <summary>Said under the name; with one, the name shows also when it isn't cut.</summary>
        public string Hint { get; set; } = "";

        /// <summary>Once, before it is shown.</summary>
        /// <param name="beside">The rect the tooltip stands right of; null for over this one.</param>
        public void Attach(Tooltip tooltip, RectTransform? beside = null)
        {
            Wire(tooltip, beside);
        }

        protected override bool TryDescribe(out string name, StringBuilder body)
        {
            name = Name.text;
            body.Append(Hint);
            return Hint.Length > 0 || Name.preferredWidth > Name.rectTransform.rect.width;
        }
    }
}
