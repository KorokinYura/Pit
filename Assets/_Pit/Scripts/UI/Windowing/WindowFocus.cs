using Pit.UI.Common;
using VContainer.Unity;

namespace Pit.UI.Windowing
{
    /// <summary>
    /// A press of any mouse button on a window, on whatever is in it, focuses the window; it ticks before the
    /// EventSystem, so the window is in front before the pressed control acts.
    /// </summary>
    public sealed class WindowFocus : ITickable
    {
        private readonly PointerPress _press;
        private readonly WindowStack _windows;

        public WindowFocus(PointerPress press, WindowStack windows)
        {
            _press = press;
            _windows = windows;
        }

        public void Tick()
        {
            if (!_press.TryFind(out var pressed) || pressed == null)
            {
                return;
            }

            var view = pressed.GetComponentInParent<WindowView>();
            if (view != null)
            {
                _windows.Focus(view);
            }
        }
    }
}
