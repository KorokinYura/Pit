using Pit.Presentation.Input;
using Pit.UI.Common;
using Pit.UI.Windowing;
using UnityEngine;
using VContainer.Unity;

namespace Pit.UI
{
    /// <summary>
    /// Drives the UI once per frame, after the presentation loop of the same frame: the scale, the UI's keys, then the
    /// open windows, so a window closed this frame reads nothing.
    /// </summary>
    public sealed class UiLoop : ILateTickable
    {
        private readonly UiScale _scale;
        private readonly Controls _controls;
        private readonly WindowStack _windows;

        public UiLoop(UiScale scale, Controls controls, WindowStack windows)
        {
            _scale = scale;
            _controls = controls;
            _windows = windows;
        }

        public void LateTick()
        {
            _scale.Sync(Screen.height);
            if (_controls.Actions != null && _controls.Actions.Ui.CloseWindow.WasPerformedThisFrame())
            {
                _windows.CloseNewest();
            }

            _windows.Refresh();
        }
    }
}
