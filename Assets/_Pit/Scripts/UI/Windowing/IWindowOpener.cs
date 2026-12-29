using Unity.Entities;

namespace Pit.UI.Windowing
{
    /// <summary>What a window's controller may do with windows, its own included: <see cref="WindowStack"/> hands itself over as this.</summary>
    public interface IWindowOpener
    {
        /// <summary>Whether the game has this window now.</summary>
        bool CanOpen(WindowId id);

        /// <summary>Opens a window, or focuses the open one: in front, and the first that Esc closes.</summary>
        IWindow Open(WindowId id, Entity character = default);

        /// <summary>The same; does nothing, and is false, while the game doesn't have this window.</summary>
        bool TryOpen(WindowId id, Entity character = default);

        /// <summary>What a window's key or button does: closes the focused one, focuses another open one, opens a closed one.</summary>
        void Toggle(WindowId id, Entity character = default);

        /// <summary>Whether it is in front, the first that Esc closes.</summary>
        bool IsFocused(IWindow window);

        /// <summary>Closes a window; one that isn't open is left alone.</summary>
        void Close(IWindow window);

        bool IsOpen(WindowId id, Entity character = default);
    }
}
