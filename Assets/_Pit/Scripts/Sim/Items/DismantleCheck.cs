namespace Pit.Sim.Items
{
    /// <summary>DismantleRule's answer for a stash slot, the item checked before the lock; each refusal has its words in ItemRefusals.</summary>
    public enum DismantleCheck
    {
        Allowed = 0,
        /// <summary>The slot is locked (ItemRefusals.Locked).</summary>
        Locked = 10,
        /// <summary>An empty slot, or an item that yields no crystals by its kind (ItemRefusals.NotDismantlable).</summary>
        NotDismantlable = 20,
    }
}
