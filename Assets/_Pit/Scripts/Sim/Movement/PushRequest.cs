using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Movement
{
    /// <summary>One-tick request: knock the target back. ApplyPushSystem shortens it by the target's resistance and starts the Push.</summary>
    public struct PushRequest : IComponentData
    {
        public Entity Target;
        /// <summary>Who pushes; only the order of a tick's requests reads it.</summary>
        public Entity Source;
        /// <summary>A unit vector.</summary>
        public float2 Direction;
        /// <summary>Tiles, before the target's resistance.</summary>
        public float Distance;
    }
}
