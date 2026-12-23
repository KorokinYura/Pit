using Pit.Sim.Locations;
using Pit.Sim.Roster;
using Unity.Entities;

namespace Pit.Sim.Units
{
    /// <summary>
    /// The one definition of a living unit: an entity that is a unit (UnitFactory's components, Team and Dead among them)
    /// with Dead disabled. A character in the hub is no unit and a destroyed entity has nothing, so neither is alive.
    /// Built in OnUpdate from up-to-date read-only lookups.
    /// </summary>
    public struct LivingUnits
    {
        private ComponentLookup<Team> _teams;
        private ComponentLookup<Dead> _dead;
        private EntityManager _entities;

        public LivingUnits(ComponentLookup<Team> teams, ComponentLookup<Dead> dead, EntityManager entities)
        {
            _teams = teams;
            _dead = dead;
            _entities = entities;
        }

        public bool IsAlive(Entity unit)
        {
            return _teams.HasComponent(unit) && _dead.HasComponent(unit) && !_dead.IsComponentEnabled(unit);
        }

        /// <summary>
        /// A living unit in the same location as <paramref name="other"/>; the location of <paramref name="other"/> is read
        /// only once <paramref name="unit"/> is known to be alive.
        /// </summary>
        public bool IsAliveInLocationOf(Entity unit, Entity other)
        {
            return IsAlive(unit) && _entities.GetSharedComponent<LocationId>(unit).Index == _entities.GetSharedComponent<LocationId>(other).Index;
        }

        /// <summary>
        /// Still in the life it had in <paramref name="sinceTick"/>, in the same location as <paramref name="other"/>: alive
        /// there, and not fallen in that tick or later (Fallen.HasFallenSince; a Rejoin may raise a character before anyone
        /// sees it dead). An enemy never falls.
        /// </summary>
        public bool IsStillAliveInLocationOf(Entity unit, Entity other, uint sinceTick, in ComponentLookup<Fallen> fallen)
        {
            return IsAliveInLocationOf(unit, other) && !(fallen.TryGetComponent(unit, out var fall) && fall.HasFallenSince(sinceTick));
        }

        /// <summary>
        /// Who damage to <paramref name="target"/> that outlives the moment it was caused in is credited to: its source while
        /// that is a living unit in the target's location, else Entity.Null (a source that died, is in the hub, is in another
        /// location or was destroyed gets no credit).
        /// </summary>
        public Entity CreditedSource(Entity source, Entity target)
        {
            return IsAliveInLocationOf(source, target) ? source : Entity.Null;
        }

        /// <summary>A living unit in the location with <paramref name="locationIndex"/>.</summary>
        public bool IsAliveIn(Entity unit, int locationIndex)
        {
            return IsAlive(unit) && _entities.GetSharedComponent<LocationId>(unit).Index == locationIndex;
        }
    }
}
