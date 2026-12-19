using Pit.Sim.Roster;
using Unity.Entities;

namespace Pit.Presentation.Roster
{
    /// <summary>The one live read of whether a character is in the hub (the roster's snapshot answers as of the last tick it read).</summary>
    public sealed class CharacterPlace
    {
        private readonly EntityManager _entityManager;

        public CharacterPlace(World world)
        {
            _entityManager = world.EntityManager;
        }

        /// <summary>
        /// In the pool, or in a group that is in the hub; a fallen one too (<see cref="CharacterHealth.IsFallen"/> tells). Not
        /// in the hub when its group no longer exists, nor for an entity that is no character.
        /// </summary>
        public bool IsInHub(Entity character)
        {
            if (!_entityManager.HasComponent<GroupMember>(character))
            {
                return false;
            }

            var group = _entityManager.GetComponentData<GroupMember>(character).Group;
            return group == Entity.Null
                || (_entityManager.HasComponent<Group>(group) && _entityManager.GetComponentData<Group>(group).Location == Entity.Null);
        }
    }
}
