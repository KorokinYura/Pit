using Unity.Entities;

namespace Pit.UI.Windowing
{
    /// <summary>
    /// Makes the controller of one window id. Registered in <see cref="UiInstaller"/>, one per id, each injecting what its
    /// controllers need, so several controllers of one window exist without resolving them from the container.
    /// </summary>
    public interface IWindowFactory
    {
        WindowId Id { get; }

        /// <summary>The controller over an open view. It keeps <paramref name="windows"/> to open and close windows later, not while it is being created.</summary>
        IWindow Create(WindowView view, Entity character, IWindowOpener windows);
    }
}
