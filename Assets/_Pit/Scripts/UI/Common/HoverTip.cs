using UnityEngine;
using UnityEngine.EventSystems;

namespace Pit.UI.Common
{
    /// <summary>While the pointer is over it, says in the tooltip what it is and does.</summary>
    public sealed class HoverTip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private Tooltip _tooltip = null!;
        private string _name = "";
        private string _description = "";
        private RectTransform? _beside;
        private bool _isShown;

        /// <summary>Once, before it is shown.</summary>
        /// <param name="beside">The rect the tooltip stands right of; null for over this one.</param>
        public void Attach(Tooltip tooltip, string name, string description, RectTransform? beside = null)
        {
            _tooltip = tooltip;
            _name = name;
            _description = description;
            _beside = beside;
        }

        public void OnPointerEnter(PointerEventData pointer)
        {
            // Over what is dragged it would be in the way.
            if (pointer.pointerDrag != null)
            {
                return;
            }

            _isShown = true;
            var rect = (RectTransform)transform;
            if (_beside != null)
            {
                _tooltip.ShowBeside(rect, _beside, _name, _description);
            }
            else
            {
                _tooltip.Show(rect, rect, _name, _description);
            }
        }

        public void OnPointerExit(PointerEventData pointer)
        {
            Hide();
        }

        // A hidden one doesn't hear that the pointer left.
        private void OnDisable()
        {
            Hide();
        }

        private void Hide()
        {
            // The tooltip may be gone before this, with the scene.
            if (_isShown && _tooltip != null)
            {
                _tooltip.Hide();
            }

            _isShown = false;
        }
    }
}
