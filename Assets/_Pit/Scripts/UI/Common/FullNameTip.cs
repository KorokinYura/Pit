using System.Text;
using TMPro;
using UnityEngine;

namespace Pit.UI.Common
{
    /// <summary>While the pointer is over it, shows a text that doesn't fit its place in full, in the tooltip.</summary>
    public sealed class FullNameTip : PointerTip
    {
        public TMP_Text Name = null!;

        /// <summary>
        /// A second text of the same object that may be cut too: whole under the name while it is. It has no tip of its own,
        /// which this one, on the object around it, would write over.
        /// </summary>
        public TMP_Text? Detail { get; set; }

        /// <summary>Said last; with one, the name shows also when it isn't cut.</summary>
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
            bool isDetailCut = Detail != null && IsCut(Detail);
            if (isDetailCut)
            {
                default(RawText).Append(body, Detail!.text);
                if (Hint.Length > 0)
                {
                    body.Append('\n');
                }
            }

            body.Append(Hint);
            return Hint.Length > 0 || isDetailCut || IsCut(Name);
        }

        private bool IsCut(TMP_Text text)
        {
            return text.preferredWidth > text.rectTransform.rect.width;
        }
    }
}
