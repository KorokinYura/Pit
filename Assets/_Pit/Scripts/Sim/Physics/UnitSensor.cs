using Pit.Sim.Core;
using Pit.Sim.Units;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace Pit.Sim.Physics
{
    /// <summary>
    /// Finds living units around a body through the physics world. Bodies come from the last physics step, so each hit
    /// is re-checked against the entity's current components; distances are edge distances from current positions.
    /// Locations are far apart, so a query never sees another location.
    /// </summary>
    public struct UnitSensor
    {
        private CollisionWorld _collisionWorld;
        private ComponentLookup<PersistentId> _persistentIds;
        private ComponentLookup<Dead> _dead;
        private ComponentLookup<BodyRadius> _radii;
        private ComponentLookup<LocalTransform> _transforms;

        public UnitSensor(CollisionWorld collisionWorld, ComponentLookup<PersistentId> persistentIds, ComponentLookup<Dead> dead, ComponentLookup<BodyRadius> radii, ComponentLookup<LocalTransform> transforms)
        {
            _collisionWorld = collisionWorld;
            _persistentIds = persistentIds;
            _dead = dead;
            _radii = radii;
            _transforms = transforms;
        }

        /// <summary>The living unit on <paramref name="layers"/> nearest by edge distance; ties go to the smaller PersistentId.</summary>
        public bool TryFindNearest(in UnitBody origin, float maxEdgeDistance, uint layers, Entity self, out Entity nearest)
        {
            var candidates = Overlap(origin, maxEdgeDistance, layers);
            nearest = Entity.Null;
            float nearestDistance = float.MaxValue;
            ulong nearestId = ulong.MaxValue;
            for (int i = 0; i < candidates.Length; i++)
            {
                var candidate = _collisionWorld.Bodies[candidates[i]].Entity;
                if (!TryMeasure(origin, maxEdgeDistance, self, candidate, out float distance))
                {
                    continue;
                }

                ulong id = _persistentIds.HasComponent(candidate) ? _persistentIds[candidate].Value : 0;
                if (distance < nearestDistance || (distance == nearestDistance && id < nearestId))
                {
                    nearest = candidate;
                    nearestDistance = distance;
                    nearestId = id;
                }
            }

            candidates.Dispose();
            return nearest != Entity.Null;
        }

        public bool HasAny(in UnitBody origin, float maxEdgeDistance, uint layers, Entity self)
        {
            var candidates = Overlap(origin, maxEdgeDistance, layers);
            bool found = false;
            for (int i = 0; i < candidates.Length && !found; i++)
            {
                found = TryMeasure(origin, maxEdgeDistance, self, _collisionWorld.Bodies[candidates[i]].Entity, out _);
            }

            candidates.Dispose();
            return found;
        }

        /// <summary>Indices of bodies on the layers whose bounds touch a box around the origin; one extra unit covers the other body's radius.</summary>
        private NativeList<int> Overlap(in UnitBody origin, float maxEdgeDistance, uint layers)
        {
            var halfExtent = new float3(maxEdgeDistance + origin.Radius + 1f);
            var center = new float3(origin.Position, 0f);
            var input = new OverlapAabbInput
            {
                Aabb = new Aabb { Min = center - halfExtent, Max = center + halfExtent },
                Filter = default(CollisionLayers).ForQuery(layers),
            };
            var candidates = new NativeList<int>(16, Allocator.Temp);
            _collisionWorld.OverlapAabb(input, ref candidates);
            return candidates;
        }

        /// <summary>True for a living unit other than self within the edge distance, measured from its current position.</summary>
        private bool TryMeasure(in UnitBody origin, float maxEdgeDistance, Entity self, Entity candidate, out float distance)
        {
            distance = 0f;
            if (candidate == self || !_transforms.HasComponent(candidate) || !_radii.HasComponent(candidate)
                || !_dead.HasComponent(candidate) || _dead.IsComponentEnabled(candidate))
            {
                return false;
            }

            var body = new UnitBody(_transforms[candidate].Position.xy, _radii[candidate].Value);
            distance = origin.EdgeDistanceTo(body);
            return distance <= maxEdgeDistance;
        }
    }
}
