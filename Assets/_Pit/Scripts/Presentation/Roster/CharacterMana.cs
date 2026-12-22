using Pit.Sim.Stats;
using Unity.Entities;

namespace Pit.Presentation.Roster
{
    /// <summary>The one read of a character's mana, out in a location or not.</summary>
    public sealed class CharacterMana
    {
        private readonly EntityManager _entityManager;
        private readonly CharacterHealth _health;

        public CharacterMana(World world, CharacterHealth health)
        {
            _entityManager = world.EntityManager;
            _health = health;
        }

        /// <summary>Its unit's mana; without a unit, in the hub, a character is full; a fallen one has none.</summary>
        public (int Current, int Max) Read(Entity character)
        {
            int max = _entityManager.GetComponentData<FinalStats>(character).Value.MaxMana;
            if (_health.IsFallen(character))
            {
                return (0, max);
            }

            return (_entityManager.HasComponent<Mana>(character) ? _entityManager.GetComponentData<Mana>(character).Current : max, max);
        }
    }
}
