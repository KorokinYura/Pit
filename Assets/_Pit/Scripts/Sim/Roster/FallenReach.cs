using Pit.Sim.Locations;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Sim.Roster
{
    /// <summary>
    /// Whether a dead group member's body can be raised, for everyone who chooses or checks one before the request: whom to raise
    /// (RaiseTargets on autobattle, ManualOrders for the one the player names) and whether a FallenAlly skill starts and lands (SkillHits). The member is
    /// fallen, its body lies in the location and it doesn't get up yet. ReviveSystem checks again, by itself, when it handles
    /// the request, that the member is still fallen and its body doesn't get up yet.
    /// Whose group the member is in is the caller's question, and so is whether the place is in reach (SkillReach.IsInRange,
    /// from the user's edge; walls don't matter). Built in OnUpdate from up-to-date read-only lookups.
    /// </summary>
    public struct FallenReach
    {
        private ComponentLookup<Fallen> _fallen;
        private ComponentLookup<FallenBody> _bodies;
        private ComponentLookup<LocalTransform> _transforms;
        private EntityManager _entities;

        public FallenReach(ComponentLookup<Fallen> fallen, ComponentLookup<FallenBody> bodies, ComponentLookup<LocalTransform> transforms, EntityManager entities)
        {
            _fallen = fallen;
            _bodies = bodies;
            _transforms = transforms;
            _entities = entities;
        }

        /// <summary>
        /// Where the body lies that a skill can raise (a world position); false when the member is not fallen, has no body yet
        /// (right after a load), lies in another location or already gets up.
        /// </summary>
        public bool TryFindPlace(Entity member, int locationIndex, out float2 place)
        {
            place = default;
            if (!_fallen.HasComponent(member) || !_fallen.IsComponentEnabled(member))
            {
                return false;
            }

            var body = _fallen[member].Body;
            if (!_bodies.TryGetComponent(body, out var lying) || lying.IsRising || _entities.GetSharedComponent<LocationId>(body).Index != locationIndex)
            {
                return false;
            }

            place = _transforms[body].Position.xy;
            return true;
        }
    }
}
