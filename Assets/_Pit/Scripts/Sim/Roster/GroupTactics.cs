using Unity.Entities;

namespace Pit.Sim.Roster
{
    /// <summary>A group's autobattle settings; every group has it, a new one in the mode its request chose.</summary>
    public struct GroupTactics : IComponentData
    {
        public GroupTargetMode Mode;
    }
}
