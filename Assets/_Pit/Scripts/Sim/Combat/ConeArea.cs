using Pit.Sim.Physics;
using Unity.Mathematics;

namespace Pit.Sim.Combat
{
    /// <summary>
    /// The ground a cone skill hits: a sector from its user's center, at most a half circle. SkillHits.CollectCone asks it
    /// which bodies stand in it.
    /// </summary>
    public readonly struct ConeArea
    {
        /// <summary>The tip: the user's center.</summary>
        public readonly float2 Apex;
        /// <summary>The way it points, a unit vector along the ground.</summary>
        public readonly float2 Direction;
        /// <summary>From the tip to the arc.</summary>
        public readonly float Reach;
        /// <summary>One side as a unit vector, with the cone turned to point along the x axis; the other side mirrors it.</summary>
        private readonly float2 _side;

        /// <param name="halfAngle">From its direction to each side, in radians; a right angle at most.</param>
        public ConeArea(float2 apex, float2 direction, float reach, float halfAngle)
        {
            Apex = apex;
            Direction = direction;
            Reach = reach;
            math.sincos(halfAngle, out float sin, out float cos);
            _side = new float2(cos, sin);
        }

        /// <summary>From its direction to each side, in radians.</summary>
        public float HalfAngle => math.atan2(_side.y, _side.x);

        /// <summary>The body touches the sector: its center is inside, or its edge lies over the arc, a side or the tip.</summary>
        public bool Overlaps(in UnitBody body)
        {
            var offset = body.Position - Apex;
            if (math.length(offset) - body.Radius > Reach)
            {
                return false;
            }

            // The sector is the same on both sides of its direction, so the body is measured against the side it stands on.
            var local = new float2(math.dot(offset, Direction), math.abs((Direction.x * offset.y) - (Direction.y * offset.x)));
            if (local.y * _side.x <= local.x * _side.y)
            {
                return true;
            }

            var nearest = _side * math.clamp(math.dot(local, _side), 0f, Reach);
            return math.distance(local, nearest) <= body.Radius;
        }
    }
}
