namespace Pit.UI.Shop
{
    /// <summary>What adding to a shop list did.</summary>
    public enum ListAdd
    {
        Added = 0,
        /// <summary>A new line on a list at its capacity: nothing added.</summary>
        Full = 1,
        /// <summary>No unit to add.</summary>
        Nothing = 2,
    }
}
