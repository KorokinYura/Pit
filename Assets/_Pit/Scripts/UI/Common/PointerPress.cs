using System.Collections.Generic;
using Pit.Presentation.Input;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Pit.UI.Common
{
    /// <summary>
    /// What a press of any mouse button is on. It asks the EventSystem what is under the pointer, since a control keeps its
    /// press from everything around it.
    /// </summary>
    public sealed class PointerPress
    {
        private readonly Controls _controls;
        private readonly List<RaycastResult> _hits = new List<RaycastResult>();

        public PointerPress(Controls controls)
        {
            _controls = controls;
        }

        /// <summary>Whether a button went down this frame.</summary>
        /// <param name="pressed">What is on top under the pointer; null for nothing of the interface.</param>
        public bool TryFind(out GameObject? pressed)
        {
            pressed = null;
            var eventSystem = EventSystem.current;
            if (_controls.Actions == null || eventSystem == null || !IsPressed(_controls.Actions.Ui.Press))
            {
                return false;
            }

            var pointer = new PointerEventData(eventSystem) { position = _controls.Actions.World.Point.ReadValue<Vector2>() };
            eventSystem.RaycastAll(pointer, _hits);
            // Only what is on top: something over a window, the debug panel for one, is none of it.
            pressed = _hits.Count > 0 ? _hits[0].gameObject : null;
            return true;
        }

        /// <summary>Whether one of the action's buttons went down this frame, also while another is held, which the action itself doesn't tell.</summary>
        private bool IsPressed(InputAction press)
        {
            foreach (var control in press.controls)
            {
                if (control is ButtonControl button && button.wasPressedThisFrame)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
