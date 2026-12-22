using Unity.Mathematics;
using UnityEngine;

namespace Pit.Presentation.Settings
{
    /// <summary>The real window: <see cref="Screen"/> and <see cref="Application"/>.</summary>
    public sealed class UnityScreen : IScreen
    {
        public FullScreenMode Mode => Screen.fullScreenMode;

        public bool IsEditor => Application.isEditor;

        public bool IsFocused => Application.isFocused;

        public void SetMode(FullScreenMode mode, int2 windowedSize)
        {
            // The display the window is on, so a window on a second monitor stays there.
            var display = Screen.mainWindowDisplayInfo;
            var desktop = new int2(display.width, display.height);
            if (mode == FullScreenMode.Windowed)
            {
                var size = math.min(windowedSize, desktop);
                Screen.SetResolution(size.x, size.y, FullScreenMode.Windowed);
                return;
            }

            Screen.SetResolution(desktop.x, desktop.y, mode);
        }
    }
}
