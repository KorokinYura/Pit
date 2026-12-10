using Unity.Entities;

namespace Pit.UI.Windowing
{
    /// <summary>An open window's controller. Only <see cref="WindowStack"/> calls it; to open or close a window, itself included, it asks the <see cref="IWindowOpener"/> its factory was given.</summary>
    public interface IWindow
    {
        WindowId Id { get; }

        WindowKind Kind { get; }

        /// <summary>The character a character window belongs to; <see cref="Entity.Null"/> for a global one.</summary>
        Entity Character { get; }

        /// <summary>Every frame while open, after the presentation: reads the world and redraws what changed.</summary>
        void Refresh();

        /// <summary>The window was closed and its view is about to go: lets go of what it holds. Never refreshed again.</summary>
        void Close();
    }
}
