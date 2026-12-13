namespace Pit.UI.Common
{
    /// <summary>Where a shown item is: it decides what its tooltip says can be done with it.</summary>
    public enum ItemPlace
    {
        /// <summary>Nothing is said: the bottom bar.</summary>
        Elsewhere = 0,
        /// <summary>A slot of an inventory window's bag.</summary>
        Inventory = 10,
        /// <summary>An equipment slot of an inventory window.</summary>
        Equipment = 20,
        /// <summary>A slot of the stash window.</summary>
        Stash = 30,
    }
}
