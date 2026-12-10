using Unity.Entities;

namespace Pit.UI.Windowing
{
    /// <summary>What a window's controller may do with windows, its own included: <see cref="WindowStack"/> hands itself over as this.</summary>
    public interface IWindowOpener
    {
        /// <summary>Opens a window, or brings the open one to the front (and makes it the newest).</summary>
        IWindow Open(WindowId id, Entity character = default);

        /// <summary>Closes a window; one that isn't open is left alone.</summary>
        void Close(IWindow window);

        bool IsOpen(WindowId id, Entity character = default);
    }
}
