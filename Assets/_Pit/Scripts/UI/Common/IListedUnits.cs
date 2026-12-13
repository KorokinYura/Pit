namespace Pit.UI.Common
{
    /// <summary>Units of stash slots listed somewhere (the shop's Sell list): <see cref="StashOrder"/> leaves out a stack wholly listed.</summary>
    public interface IListedUnits
    {
        /// <summary>Changes whenever the set of wholly listed slots changed (a count that leaves a stack partly listed needn't).</summary>
        uint Version { get; }

        int ListedOf(int stashSlot);
    }
}
