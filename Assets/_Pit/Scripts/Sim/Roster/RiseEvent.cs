using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Roster
{
    /// <summary>Event (with SimEvent) for a fallen character that starts to get up: it stands SimConfig.RiseTicks later.</summary>
    public struct RiseEvent : IComponentData
    {
        public Entity Character;
        public int LocationIndex;
        /// <summary>World position of its body.</summary>
        public float2 Position;
    }
}
