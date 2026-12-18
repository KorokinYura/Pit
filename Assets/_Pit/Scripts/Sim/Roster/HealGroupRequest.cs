#if UNITY_EDITOR || DEVELOPMENT_BUILD
using Unity.Entities;

namespace Pit.Sim.Roster
{
    /// <summary>
    /// A test tool (the debug panel's Heal group): full health for every living member of a group that is in a location, and
    /// its fallen members raised as Rejoin raises them, without its delay. Only in the editor and development builds.
    /// </summary>
    public struct HealGroupRequest : IComponentData
    {
        public Entity Group;
    }
}
#endif
