using Unity.Entities;

namespace Pit.UI.Windowing
{
    /// <summary>An open window's controller. Only <see cref="WindowStack"/> calls it; to open or close a window, itself included, it asks the <see cref="IWindowOpener"/> its factory was given.</summary>
    public interface IWindow
    {
        WindowId Id { get; }

        WindowKind Kind { get; }

        /// <summary>The character a character window belongs to; <see cref="Entity.Null"/> for a global or a free one.</summary>
        Entity Character { get; }

        /// <summary>Every frame while open, after the presentation: reads the world and redraws what changed.</summary>
        /// <param name="now">In seconds, going on while the game is paused.</param>
        void Refresh(float now);

        /// <summary>The window was closed: lets go of what it holds. Never refreshed again. Its view goes back to its pool next, for another opening, or is already gone when the scene was unloaded before the scope was disposed.</summary>
        void Close();
    }
}
