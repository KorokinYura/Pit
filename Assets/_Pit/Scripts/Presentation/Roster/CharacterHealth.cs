using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Entities;

namespace Pit.Presentation.Roster
{
    /// <summary>The one read of a character's health, out in a location or not.</summary>
    public sealed class CharacterHealth
    {
        private readonly EntityManager _entityManager;

        public CharacterHealth(World world)
        {
            _entityManager = world.EntityManager;
        }

        /// <summary>Its unit's health; without a unit, in the hub, a character is whole, or has none when it is fallen.</summary>
        public (int Current, int Max) Read(Entity character)
        {
            int max = _entityManager.GetComponentData<FinalStats>(character).Value.MaxHp;
            if (_entityManager.HasComponent<Health>(character))
            {
                return (_entityManager.GetComponentData<Health>(character).Current, max);
            }

            bool isFallen = _entityManager.HasComponent<Fallen>(character) && _entityManager.IsComponentEnabled<Fallen>(character);
            return (isFallen ? 0 : max, max);
        }
    }
}
