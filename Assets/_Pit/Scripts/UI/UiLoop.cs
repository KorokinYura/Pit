using Pit.Presentation.Input;
using Pit.UI.BottomBar;
using Pit.UI.Common;
using Pit.UI.GroupPanel;
using Pit.UI.Groups;
using Pit.UI.Windowing;
using UnityEngine;
using VContainer.Unity;

namespace Pit.UI
{
    /// <summary>
    /// Drives the UI once per frame, after the presentation loop of the same frame: the scale, the key that closes
    /// windows, the groups' waiting reorders, the open windows (so one closed this frame reads nothing), the group
    /// panel, then the bottom bar.
    /// </summary>
    public sealed class UiLoop : ILateTickable
    {
        private readonly UiScale _scale;
        private readonly Controls _controls;
        private readonly GroupReorders _reorders;
        private readonly WindowStack _windows;
        private readonly GroupPanelController _panel;
        private readonly BottomBarController _bar;

        public UiLoop(UiScale scale, Controls controls, GroupReorders reorders, WindowStack windows, GroupPanelController panel, BottomBarController bar)
        {
            _scale = scale;
            _controls = controls;
            _reorders = reorders;
            _windows = windows;
            _panel = panel;
            _bar = bar;
        }

        public void LateTick()
        {
            _scale.Sync(Screen.height);
            // Esc leaves the text field being typed in; the window it is in stays.
            if (_controls.Actions != null && _controls.Actions.Ui.CloseWindow.WasPerformedThisFrame() && !_controls.TryLeaveField())
            {
                _windows.CloseFocused();
            }

            _reorders.Sync();
            _windows.Refresh();
            _panel.Refresh();
            // Unscaled: the running lights and the rejection line go on while the game is paused.
            _bar.Refresh(Time.unscaledTime);
        }
    }
}
