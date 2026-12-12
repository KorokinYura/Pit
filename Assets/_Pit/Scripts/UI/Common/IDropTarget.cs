namespace Pit.UI.Common
{
    /// <summary>What a drag can be dropped on. It is <see cref="UiDrag.Add"/>ed to be lit, and its drop handler calls <see cref="UiDrag.DropOn"/>.</summary>
    public interface IDropTarget
    {
        /// <summary>Whether it would take the payload.</summary>
        bool Accepts(in DragPayload payload);

        /// <summary>Shows that it would take what is dragged, or no longer.</summary>
        void Light(bool isLit);

        /// <summary>The payload was let go on it, also one it doesn't take: then it only may say why.</summary>
        void Drop(in DragPayload payload);
    }
}
