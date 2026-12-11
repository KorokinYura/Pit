using Pit.Presentation.Roster;
using Pit.Sim.Core;
using Pit.Sim.Roster;
using Unity.Entities;

namespace Pit.UI.Groups
{
    /// <summary>What a drag of a character carries: the character the dragged row showed. The default value is no drag.</summary>
    public readonly struct CharacterDrag
    {
        public readonly Entity Character;
        /// <summary>The character's PersistentId.</summary>
        public readonly ulong Id;

        public CharacterDrag(in RosterCharacter drawn)
        {
            Character = drawn.Character;
            Id = drawn.Id;
        }

        public bool IsNone => Character == Entity.Null;

        /// <summary>Whether the character is still the one that was drawn.</summary>
        public bool IsStillThere(EntityManager entityManager)
        {
            return entityManager.HasComponent<GroupMember>(Character)
                && entityManager.HasComponent<PersistentId>(Character)
                && entityManager.GetComponentData<PersistentId>(Character).Value == Id;
        }
    }
}
