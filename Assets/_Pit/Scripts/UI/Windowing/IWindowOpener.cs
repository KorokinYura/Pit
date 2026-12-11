using Unity.Entities;

namespace Pit.UI.Windowing
{
    /// <summary>What a window's controller may do with windows, its own included: <see cref="WindowStack"/> hands itself over as this.</summary>
    public interface IWindowOpener
    {
        /// <summary>Opens a window, or focuses the open one: in front, and the first that Esc closes.</summary>
        IWindow Open(WindowId id, Entity character = default);

        /// <summary>Closes a window; one that isn't open is left alone.</summary>
        void Close(IWindow window);

        bool IsOpen(WindowId id, Entity character = default);
    }
}
