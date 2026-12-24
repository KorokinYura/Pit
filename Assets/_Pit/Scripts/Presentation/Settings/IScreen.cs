using Unity.Mathematics;
using UnityEngine;

namespace Pit.Presentation.Settings
{
    /// <summary>
    /// The game's window, as <see cref="ScreenMode"/>, <see cref="Input.FieldDetails"/> and the UI's statistics see it: a seam over Unity's static
    /// <see cref="Screen"/> and <see cref="Application"/>.
    /// </summary>
    public interface IScreen
    {
        /// <summary>The mode the window shows now; a switch asked for shows after the frame.</summary>
        FullScreenMode Mode { get; }

        /// <summary>True in the Unity editor, whose game view has no window mode of its own.</summary>
        bool IsEditor { get; }

        /// <summary>Whether the window has the keyboard; false after Alt+Tab.</summary>
        bool IsFocused { get; }

        /// <summary>Full screen at the display's resolution, or a window of <paramref name="windowedSize"/> clamped to the display.</summary>
        void SetMode(FullScreenMode mode, int2 windowedSize);
    }
}
