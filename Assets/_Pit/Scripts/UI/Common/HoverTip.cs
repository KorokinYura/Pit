using System.Text;
using UnityEngine;

namespace Pit.UI.Common
{
    /// <summary>While the pointer is over it, says in the tooltip what it is and does; nothing while its name is empty.</summary>
    public sealed class HoverTip : PointerTip
    {
        private string _name = "";
        private string _description = "";

        /// <summary>Once, before it is shown.</summary>
        /// <param name="beside">The rect the tooltip stands right of; null for over this one.</param>
        public void Attach(Tooltip tooltip, string name, string description, RectTransform? beside = null)
        {
            Wire(tooltip, beside);
            Say(name, description);
        }

        /// <summary>Once, before it is shown.</summary>
        /// <param name="side">Where the tooltip stands to <paramref name="by"/>.</param>
        public void Attach(Tooltip tooltip, string name, string description, TipSide side, RectTransform by)
        {
            Wire(tooltip, side, by);
            Say(name, description);
        }

        /// <summary>Writes the tooltip anew only for other words, so it may be told the same every frame.</summary>
        public void Say(string name, string description)
        {
            if (name == _name && description == _description)
            {
                return;
            }

            _name = name;
            _description = description;
            Refresh();
        }

        protected override bool TryDescribe(out string name, StringBuilder body)
        {
            name = _name;
            body.Append(_description);
            return name.Length > 0;
        }
    }
}
