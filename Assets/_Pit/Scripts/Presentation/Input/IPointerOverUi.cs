namespace Pit.Presentation.Input
{
    /// <summary>Whether the pointer is over a UI that takes it, so the world must not get the click.</summary>
    public interface IPointerOverUi
    {
        /// <summary>Valid when polled in Update, not from an input action's callback.</summary>
        bool IsPointerOverUi();
    }
}
