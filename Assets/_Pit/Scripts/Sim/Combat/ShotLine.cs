using Pit.Sim.Physics;
using Unity.Mathematics;
using Unity.Physics;

namespace Pit.Sim.Combat
{
    /// <summary>
    /// Whether a shot can fly straight from one point to another: a ray between two bodies' centers, or from one to a place,
    /// that only the static bodies of the blocked cells stop (walls, trees, rocks, fences); units never do. Asked through
    /// <see cref="SkillReach.Covers"/>, and for a shot at a place through <see cref="SkillAim.IsLineClear"/>. The collision world
    /// is the previous tick's, which for walls matters only in the world's first tick: they are not in it yet, and every line is
    /// clear.
    /// </summary>
    public readonly struct ShotLine
    {
        private readonly CollisionWorld _collisionWorld;
        private readonly CollisionFilter _walls;

        public ShotLine(in CollisionWorld collisionWorld)
        {
            _collisionWorld = collisionWorld;
            _walls = default(CollisionLayers).ForQuery(CollisionLayers.Wall);
        }

        public bool IsClear(float2 from, float2 to)
        {
            // Two bodies on one spot: nothing is between them, and a ray needs a direction.
            if (math.all(from == to))
            {
                return true;
            }

            return !_collisionWorld.CastRay(new RaycastInput
            {
                Start = new float3(from, 0f),
                End = new float3(to, 0f),
                Filter = _walls,
            });
        }
    }
}
