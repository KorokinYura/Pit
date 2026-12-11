using System.Collections.Generic;
using Pit.Presentation.Input;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using VContainer.Unity;

namespace Pit.UI.Windowing
{
    /// <summary>
    /// A press of any mouse button on a window, on whatever is in it, focuses the window. It asks the EventSystem what is
    /// under the pointer, since a control keeps its press from the window around it; it ticks before the EventSystem, so
    /// the window is in front before the control acts.
    /// </summary>
    public sealed class WindowFocus : ITickable
    {
        private readonly Controls _controls;
        private readonly WindowStack _windows;
        private readonly List<RaycastResult> _hits = new List<RaycastResult>();

        public WindowFocus(Controls controls, WindowStack windows)
        {
            _controls = controls;
            _windows = windows;
        }

        public void Tick()
        {
            var eventSystem = EventSystem.current;
            if (_controls.Actions == null || eventSystem == null || !IsPressed(_controls.Actions.Ui.Press))
            {
                return;
            }

            var pointer = new PointerEventData(eventSystem) { position = _controls.Actions.World.Point.ReadValue<Vector2>() };
            eventSystem.RaycastAll(pointer, _hits);
            // Only what is on top: something over a window, the debug panel for one, is none of it.
            if (_hits.Count == 0)
            {
                return;
            }

            var view = _hits[0].gameObject.GetComponentInParent<WindowView>();
            if (view != null)
            {
                _windows.Focus(view);
            }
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
