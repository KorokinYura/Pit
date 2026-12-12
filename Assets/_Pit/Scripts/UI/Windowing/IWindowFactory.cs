using Unity.Entities;

namespace Pit.UI.Windowing
{
    /// <summary>
    /// Sets up the views of one window id and makes their controllers. Registered in <see cref="UiInstaller"/>, one per id,
    /// each injecting what its controllers need, so several controllers of one window exist without resolving them from the
    /// container.
    /// </summary>
    public interface IWindowFactory
    {
        WindowId Id { get; }

        /// <summary>
        /// Once per view, when <see cref="WindowStack"/> makes it: what every opening of it shares (the content's attach,
        /// the rows and images it makes once, the listeners that forward to its <c>Action</c> properties).
        /// </summary>
        void Prepare(WindowView view);

        /// <summary>
        /// Per opening, on a prepared view that forgot its last opening: the reader and the controller, which sets the view's
        /// <c>Action</c> properties. It keeps <paramref name="windows"/> to open and close windows later, not while it is being created.
        /// </summary>
        IWindow Create(WindowView view, Entity character, IWindowOpener windows);
    }
}
