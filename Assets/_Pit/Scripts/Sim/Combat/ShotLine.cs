using Pit.Sim.Physics;
using Unity.Mathematics;
using Unity.Physics;

namespace Pit.Sim.Combat
{
    /// <summary>
    /// What stands between a user and its target, two questions with a filter of their own each: whether a shot can fly there
    /// (<see cref="IsClear"/>; a skill that only asks for a clear line, SkillBlob.NeedsLine, goes by it too), which only the static bodies on the wall layer stop (walls, trees, rocks), and whether a body can
    /// run there (<see cref="IsWayClear"/>), which what is low stops too (deep water, fences, stumps); units never stop either. Asked through
    /// <see cref="SkillReach.HasClearLine"/>, and for a place through <see cref="SkillAim.IsLineClear"/>. The collision world
    /// is the previous tick's, which for what never moves matters only in the world's first tick: they are not in it yet, and every
    /// line is clear.
    /// </summary>
    public readonly struct ShotLine
    {
        /// <summary>
        /// The words of a refusal for a blocked line, written once: a shot used by hand (ManualOrders) and a strike with an aimed
        /// one that the interface refuses itself say the same.
        /// </summary>
        public const string NotClear = "No clear shot.";

        /// <summary>
        /// How much thinner than the runner the body swept along its way is: physics lets a body a little into a wall it touches,
        /// and one that stands along a wall can run along it.
        /// </summary>
        private const float BodyMargin = 0.05f;

        /// <summary>Below this the target is as good as touched, and there is no way to sweep.</summary>
        private const float MinWay = 1e-4f;

        private readonly CollisionWorld _collisionWorld;
        private readonly CollisionFilter _stopsShots;
        private readonly CollisionFilter _stopsBodies;

        public ShotLine(in CollisionWorld collisionWorld)
        {
            _collisionWorld = collisionWorld;
            _stopsShots = default(CollisionLayers).ForQuery(CollisionLayers.Wall);
            _stopsBodies = default(CollisionLayers).ForQuery(CollisionLayers.StopsBodies);
        }

        /// <summary>A shot flies straight from one point to the other: a ray between two bodies' centers, or from one to a place.</summary>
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
                Filter = _stopsShots,
            });
        }

        /// <summary>
        /// The user's body fits all along the straight way to the target's edge, where its run ends: what stands behind the target
        /// is not in it.
        /// </summary>
        public bool IsWayClear(in UnitBody user, in UnitBody target)
        {
            float way = user.EdgeDistanceTo(target);
            if (way <= MinWay)
            {
                return true;
            }

            float radius = math.max(user.Radius - BodyMargin, MinWay);
            var direction = math.normalize(target.Position - user.Position);
            return !_collisionWorld.SphereCast(new float3(user.Position, 0f), radius, new float3(direction, 0f), way, _stopsBodies);
        }
    }
}
