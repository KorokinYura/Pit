using Unity.Mathematics;

namespace Pit.Sim.Physics
{
    /// <summary>A unit's footprint on the ground plane. All gameplay ranges are edge distances between footprints.</summary>
    public readonly struct UnitBody
    {
        public readonly float2 Position;
        public readonly float Radius;

        public UnitBody(float2 position, float radius)
        {
            Position = position;
            Radius = radius;
        }

        public float EdgeDistanceTo(in UnitBody other)
        {
            return math.max(0f, math.distance(Position, other.Position) - Radius - other.Radius);
        }

        public float EdgeDistanceTo(float2 point)
        {
            return math.max(0f, math.distance(Position, point) - Radius);
        }
    }
}
