using Pit.Sim.Content;

namespace Pit.Sim.Items
{
    /// <summary>How many of an item a container's plain stacks hold, as a rule that takes items counts them.</summary>
    public interface IItemCounts
    {
        int CountOf(ContentId item);
    }
}
