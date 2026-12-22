using System.Text;
using Pit.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.Enhancing
{
    /// <summary>A bonus of the item now and with one level more.</summary>
    public sealed class BonusRowView : MonoBehaviour
    {
        public TMP_Text Now = null!;
        public Image Arrow = null!;
        public TMP_Text Next = null!;

        private readonly StringBuilder _line = new StringBuilder();
        private EnhancementBonus _shown;
        private bool _hasNext;
        private bool _isDrawn;

        /// <summary>For a pooled window's next opening: written anew at its next show.</summary>
        public void Forget()
        {
            _isDrawn = false;
        }

        /// <summary>Writes only when the bonus, or whether there is a next level, changed.</summary>
        /// <param name="hasNext">The item can have one level more.</param>
        /// <param name="perInterval">How a regeneration ends: <see cref="ContentFacts.PerInterval"/>.</param>
        public void Show(in EnhancementBonus bonus, bool hasNext, UiConfig config, string perInterval)
        {
            if (_isDrawn && bonus.Equals(_shown) && hasNext == _hasNext)
            {
                return;
            }

            _isDrawn = true;
            _shown = bonus;
            _hasNext = hasNext;
            var stat = config.StatLines[bonus.Line];
            _line.Clear().Append(stat.Name).Append(' ');
            stat.AppendAmount(_line, bonus.Now, bonus.IsPercent, perInterval);
            Now.SetText(_line);
            Arrow.enabled = hasNext;
            Next.enabled = hasNext;
            if (hasNext)
            {
                stat.AppendAmount(_line.Clear(), bonus.Next, bonus.IsPercent, perInterval);
                Next.SetText(_line);
            }
        }
    }
}
