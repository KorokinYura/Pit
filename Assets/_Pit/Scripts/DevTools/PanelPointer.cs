using Pit.Presentation.Input;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pit.DevTools
{
    /// <summary>
    /// The pointer is over the debug panel: an element of the panel, not its full-screen root, is under it. Added to
    /// <see cref="PointerBlockers"/>, so clicks, the wheel and pan starts over the panel never reach the world.
    /// </summary>
    public sealed class PanelPointer : IPointerOverUi
    {
        private readonly UIDocument _document;

        public PanelPointer(UIDocument document)
        {
            _document = document;
        }

        public bool IsPointerOverUi()
        {
            // The blockers keep this check for the root scope's life; a document destroyed before that blocks nothing.
            if (_document == null)
            {
                return false;
            }

            var pointer = UnityEngine.InputSystem.Pointer.current;
            var root = _document.rootVisualElement;
            var panel = root?.panel;
            if (pointer == null || root == null || panel == null)
            {
                return false;
            }

            var screenPosition = pointer.position.ReadValue();
            // UI Toolkit's screen space starts at the top left, the Input System's at the bottom left.
            var panelPosition = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(screenPosition.x, Screen.height - screenPosition.y));
            var picked = panel.Pick(panelPosition);
            return picked != null && picked != root && picked != panel.visualTree;
        }
    }
}
