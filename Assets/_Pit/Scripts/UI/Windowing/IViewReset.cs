namespace Pit.UI.Windowing
{
    /// <summary>
    /// A part of a pooled window's view that keeps something of an opening. Before the view is handed to the next opening,
    /// <see cref="Forget"/> puts it back as it was made: cached drawn values and snapshot versions to their first value, no
    /// card, drag light or held control left, lists scrolled to their start; a part forgets its own parts too. It runs on
    /// an active view.
    /// </summary>
    public interface IViewReset
    {
        void Forget();
    }
}
