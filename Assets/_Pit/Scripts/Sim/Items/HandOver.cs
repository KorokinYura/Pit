namespace Pit.Sim.Items
{
    /// <summary>What HandOverRule answers for an item going from one character into another's container out in a location.</summary>
    public enum HandOver
    {
        Allowed = 0,
        /// <summary>Both are living units in one location, but their bodies stand farther apart than HandOverDistance.</summary>
        TooFar = 1,
        /// <summary>Not into another's inventory, not from an inventory or equipment, or not two living units in one location.</summary>
        NotHere = 2,
    }
}
