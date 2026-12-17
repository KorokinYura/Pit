namespace Pit.UI.Common
{
    /// <summary>What adding to a pick list did.</summary>
    public enum PickAdd
    {
        Added = 0,
        /// <summary>A new line on a list at its capacity: nothing added.</summary>
        Full = 1,
        /// <summary>No unit to add.</summary>
        Nothing = 2,
    }
}
