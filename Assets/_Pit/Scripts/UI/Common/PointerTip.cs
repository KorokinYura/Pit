using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Pit.UI.Common
{
    /// <summary>Shows the tooltip while the pointer is over it and there is something to say.</summary>
    public abstract class PointerTip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private Tooltip _tooltip = null!;
        private TipSide _side;
        // What the tooltip stands by; null for this one.
        private RectTransform? _by;
        private bool _isHovered;
        private bool _isShown;
        // What it says under the name, written anew each time.
        private readonly StringBuilder _body = new StringBuilder();

        /// <summary>What it says may have changed.</summary>
        public void Refresh()
        {
            bool isShown = _isHovered && TryDescribe(out string name, _body.Clear()) && Show(name, _body);
            // The tooltip may be gone before this, with the scene.
            if (_isShown && !isShown && _tooltip != null)
            {
                _tooltip.Hide();
            }

            _isShown = isShown;
        }

        /// <summary>As if the pointer left: a hidden or dragged one may not hear that it did.</summary>
        public void Leave()
        {
            _isHovered = false;
            Refresh();
        }

        /// <summary>From now on the tooltip stands right of this rect.</summary>
        public void StandBeside(RectTransform beside)
        {
            _side = TipSide.Beside;
            _by = beside;
        }

        public void OnPointerEnter(PointerEventData pointer)
        {
            // Over what is dragged it would be in the way.
            _isHovered = pointer.pointerDrag == null;
            Refresh();
        }

        public void OnPointerExit(PointerEventData pointer)
        {
            Leave();
        }

        /// <param name="beside">The rect the tooltip stands right of; null for over this one.</param>
        protected void Wire(Tooltip tooltip, RectTransform? beside)
        {
            Wire(tooltip, beside != null ? TipSide.Beside : TipSide.Over, beside);
        }

        /// <param name="side">Where the tooltip stands to <paramref name="by"/>.</param>
        /// <param name="by">The rect it stands by; null for this one.</param>
        protected void Wire(Tooltip tooltip, TipSide side, RectTransform? by)
        {
            _tooltip = tooltip;
            _side = side;
            _by = by;
        }

        /// <summary>Asked only while the pointer is over it; false when there is nothing to say.</summary>
        /// <param name="body">Empty; takes what is said under the name.</param>
        protected abstract bool TryDescribe(out string name, StringBuilder body);

        private bool Show(string name, StringBuilder description)
        {
            var rect = (RectTransform)transform;
            var by = _by != null ? _by : rect;
            switch (_side)
            {
                case TipSide.Beside:
                    _tooltip.ShowBeside(rect, by, name, description);
                    break;
                case TipSide.Below:
                    _tooltip.ShowBelow(rect, by, name, description);
                    break;
                default:
                    _tooltip.Show(rect, by, name, description);
                    break;
            }

            return true;
        }

        // A hidden one doesn't hear that the pointer left.
        private void OnDisable()
        {
            Leave();
        }
    }
}
