using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Pit.UI.Common
{
    /// <summary>While the pointer is over it, shows a name that doesn't fit its place in full, in the tooltip.</summary>
    public sealed class FullNameTip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public TMP_Text Name = null!;

        private Tooltip _tooltip = null!;
        private bool _isHovered;
        private bool _isShown;

        /// <summary>Once, before it is shown.</summary>
        public void Attach(Tooltip tooltip)
        {
            _tooltip = tooltip;
        }

        /// <summary>The name changed.</summary>
        public void Refresh()
        {
            bool isShown = _isHovered && Name.preferredWidth > Name.rectTransform.rect.width;
            if (isShown)
            {
                var rect = (RectTransform)transform;
                _tooltip.Show(rect, rect, Name.text, "");
            }
            else if (_isShown && _tooltip != null)
            {
                // It may be gone before this, with the scene.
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
            // Over the dragged name it would be in the way.
            _isHovered = pointer.pointerDrag == null;
            Refresh();
        }

        public void OnPointerExit(PointerEventData pointer)
        {
            Leave();
        }

        private void OnDisable()
        {
            Leave();
        }
    }
}
