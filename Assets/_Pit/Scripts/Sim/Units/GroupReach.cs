using Pit.Sim.Locations;
using Pit.Sim.Physics;
using Unity.Entities;
using Unity.Transforms;

namespace Pit.Sim.Units
{
    /// <summary>
    /// The one test of which group members a Group skill reaches, shared by SkillHits (who it lands on) and
    /// CharacterDecisionSystem (whether autobattle uses it): a living unit (LivingUnits) whose edge is within the skill's
    /// Range of the user's, in the user's location. Built in OnUpdate from up-to-date read-only lookups.
    /// </summary>
    public struct GroupReach
    {
        private LivingUnits _living;
        private ComponentLookup<LocalTransform> _transforms;
        private ComponentLookup<BodyRadius> _radii;
        private EntityManager _entities;

        public GroupReach(LivingUnits living, ComponentLookup<LocalTransform> transforms, ComponentLookup<BodyRadius> radii, EntityManager entities)
        {
            _living = living;
            _transforms = transforms;
            _radii = radii;
            _entities = entities;
        }

        /// <summary>
        /// Whether <paramref name="member"/> is reached from <paramref name="user"/> in the location with
        /// <paramref name="locationIndex"/>. Cheap checks first: alive (a unit has a body), then the distance, then the
        /// location (a shared component read).
        /// </summary>
        public bool Reaches(in UnitBody user, int locationIndex, Entity member, float range)
        {
            return _living.IsAlive(member)
                && user.EdgeDistanceTo(new UnitBody(_transforms[member].Position.xy, _radii[member].Value)) <= range
                && _entities.GetSharedComponent<LocationId>(member).Index == locationIndex;
        }
    }
}
