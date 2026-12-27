using System.Text;
using Pit.Sim.Stats;
using Pit.UI.Common;
using TMPro;
using UnityEngine;

namespace Pit.UI.Stats
{
    /// <summary>One stat: its name and its number, with what it does as the tooltip. It writes only what changed.</summary>
    public sealed class StatRowView : MonoBehaviour
    {
        public TMP_Text Name = null!;
        [Tooltip("As wide as the row: the pointer finds the row by it.")]
        public TMP_Text Value = null!;
        public HoverTip Tip = null!;

        /// <summary>The stat whose number it shows.</summary>
        public StatType Stat => _line.Stat;

        private StatLine _line;
        private string _description = "";
        private int _value;
        private bool _isDrawn;

        /// <summary>Once, before the first draw.</summary>
        public void Attach(UiConfig config, Tooltip tooltip, in StatLine line)
        {
            _line = line;
            Name.color = config.TextColor;
            Name.SetText(line.Name);
            Value.color = config.DigitColor;
            Tip.Attach(tooltip, line.Name, line.Description);
        }

        /// <summary>For a pooled window's next opening: written anew at its next show.</summary>
        public void Forget()
        {
            _isDrawn = false;
        }

        /// <summary>The tooltip's text in place of the stat line's own; nothing changes for an empty one.</summary>
        public void Describe(string description)
        {
            if (description.Length > 0 && !ReferenceEquals(description, _description))
            {
                _description = description;
                Tip.Say(_line.Name, description);
            }
        }

        /// <param name="text">To write with.</param>
        /// <param name="perInterval">How a regeneration ends: <see cref="ContentFacts.PerInterval"/>.</param>
        public void Show(int value, StringBuilder text, string perInterval)
        {
            if (_isDrawn && value == _value)
            {
                return;
            }

            _isDrawn = true;
            _value = value;
            _line.Append(text.Clear(), value, perInterval);
            Value.SetText(text);
        }
    }
}
