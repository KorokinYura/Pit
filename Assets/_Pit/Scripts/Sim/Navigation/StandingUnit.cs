using Pit.Sim.Physics;
using Unity.Entities;

namespace Pit.Sim.Navigation
{
    /// <summary>A place a unit takes up for the others that look for one (<see cref="StandSearch"/>).</summary>
    public struct StandingUnit
    {
        public Entity Unit;
        /// <summary>Where it stands still, or will.</summary>
        public UnitBody Body;
    }
}
