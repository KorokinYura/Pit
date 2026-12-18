using Pit.Sim.Content;

namespace Pit.Sim.Items
{
    /// <summary>
    /// How many of an item a container's plain stacks hold, and the room there is once some are taken, as a rule that takes
    /// items and adds others counts them (<see cref="InventoryEditor"/> takes and adds so).
    /// </summary>
    public interface IItemCounts
    {
        int CountOf(ContentId item);

        /// <summary>How many slots taking this many of the item empties.</summary>
        int CountEmptied(ContentId item, int count);

        /// <summary>
        /// How many more of the item fit once <paramref name="freedSlots"/> slots are emptied and
        /// <paramref name="takenCount"/> of the item itself are taken; the slots that empties are among the freed ones.
        /// </summary>
        int CalculateCapacity(ContentId item, int freedSlots, int takenCount);
    }
}
