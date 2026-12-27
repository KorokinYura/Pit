using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Entities;

namespace Pit.Presentation.Roster
{
    /// <summary>The one read of a character's health, out in a location or not, and of whether it is fallen.</summary>
    public sealed class CharacterHealth
    {
        private readonly EntityManager _entityManager;

        public CharacterHealth(World world)
        {
            _entityManager = world.EntityManager;
        }

        /// <summary>Its unit's health in whole points (<see cref="ShownPoints"/>), and whether it is fallen; without a unit, in the hub, a character is whole, or has none when it is fallen.</summary>
        public (int Current, int Max, bool IsFallen) Read(Entity character)
        {
            bool isFallen = IsFallen(character);
            var points = default(ShownPoints);
            int max = points.Health(_entityManager.GetComponentData<FinalStats>(character).Value.MaxHp);
            if (_entityManager.HasComponent<Health>(character))
            {
                return (points.Health(_entityManager.GetComponentData<Health>(character).Current), max, isFallen);
            }

            return (isFallen ? 0 : max, max, isFallen);
        }

        /// <summary>Alive with its exact maximum, which the shown points can't tell: 99.4 of 100 shows 100.</summary>
        public bool IsFull(Entity character)
        {
            return !IsFallen(character)
                && (!_entityManager.HasComponent<Health>(character)
                    || _entityManager.GetComponentData<Health>(character).Current >= _entityManager.GetComponentData<FinalStats>(character).Value.MaxHp);
        }

        /// <summary>The one read of whether a character is fallen.</summary>
        public bool IsFallen(Entity character)
        {
            return _entityManager.HasComponent<Fallen>(character) && _entityManager.IsComponentEnabled<Fallen>(character);
        }
    }
}
