using Pit.Presentation.Items;

namespace Pit.UI.Common
{
    /// <summary>
    /// Which of the stash's items a window's grid shows at all (the forge's Dismantle tab: what can be dismantled):
    /// <see cref="StashOrder"/> leaves out the rest before it counts the listed and searches (decision 44).
    /// </summary>
    public interface IStashFilter
    {
        /// <summary>Changes whenever an answer of <see cref="Shows"/> may have changed.</summary>
        uint Version { get; }

        bool Shows(in SlotItem item);
    }
}
