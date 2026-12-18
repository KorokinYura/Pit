#if UNITY_EDITOR || DEVELOPMENT_BUILD
using Unity.Entities;

namespace Pit.Sim.Combat
{
    /// <summary>
    /// A test tool (the debug panel's Kill enemies): kills every living enemy of the location the group is in. Only in the
    /// editor and development builds.
    /// </summary>
    public struct KillEnemiesRequest : IComponentData
    {
        public Entity Group;
        /// <summary>Who the kills are credited to; Entity.Null, or a unit not alive in that location: nobody.</summary>
        public Entity Killer;
    }
}
#endif
