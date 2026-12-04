using Pit.Sim.Physics;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Presentation.Units
{
    /// <summary>A unit of the watched location as of the newest tick (not interpolated): for picking and the camera.</summary>
    public readonly struct VisibleUnit
    {
        public readonly Entity Entity;
        /// <summary>Position local to the watched location, in tiles.</summary>
        public readonly float2 LocalPosition;
        public readonly float Radius;
        public readonly TeamKind Team;
        public readonly bool IsCharacter;

        public VisibleUnit(Entity entity, float2 localPosition, float radius, TeamKind team, bool isCharacter)
        {
            Entity = entity;
            LocalPosition = localPosition;
            Radius = radius;
            Team = team;
            IsCharacter = isCharacter;
        }
    }
}
