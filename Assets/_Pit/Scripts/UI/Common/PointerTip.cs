using UnityEngine;
using UnityEngine.EventSystems;

namespace Pit.UI.Common
{
    /// <summary>Shows the tooltip while the pointer is over it and there is something to say.</summary>
    public abstract class PointerTip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private Tooltip _tooltip = null!;
        private RectTransform? _beside;
        private bool _isHovered;
        private bool _isShown;

        /// <summary>What it says may have changed.</summary>
        public void Refresh()
        {
            bool isShown = _isHovered && TryDescribe(out string name, out string description) && Show(name, description);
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
            _tooltip = tooltip;
            _beside = beside;
        }

        /// <summary>Asked only while the pointer is over it; false when there is nothing to say.</summary>
        protected abstract bool TryDescribe(out string name, out string description);

        private bool Show(string name, string description)
        {
            var rect = (RectTransform)transform;
            if (_beside != null)
            {
                _tooltip.ShowBeside(rect, _beside, name, description);
            }
            else
            {
                _tooltip.Show(rect, rect, name, description);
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
