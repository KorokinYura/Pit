using Pit.Presentation.Map;
using Pit.Sim.Content;
using Pit.Sim.Locations;
using Unity.Entities;

namespace Pit.Presentation.Roster
{
    /// <summary>
    /// The newest talk with an NPC as the player sees it, from the simulation's kept answer (<see cref="LastTalk"/>), so a frame of
    /// several ticks doesn't miss it. Read-only, on the main thread after the simulation. Allocates nothing.
    /// </summary>
    public sealed class NpcTalk
    {
        private readonly WatchedLocation _watched;
        private readonly TalkReach _reach;
        private readonly EntityManager _entityManager;
        private readonly EntityQuery _last;
        private bool _hasRead;

        public NpcTalk(World world, WatchedLocation watched, TalkReach reach)
        {
            _watched = watched;
            _reach = reach;
            _entityManager = world.EntityManager;
            // Owned by the world and disposed with it.
            _last = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<LastTalk>());
        }

        /// <summary>Another one for every talk; 0 before the first.</summary>
        public uint Number { get; private set; }

        /// <summary>Who came up to the NPC.</summary>
        public Entity Character { get; private set; }

        public Entity Npc { get; private set; }

        /// <summary>The NPC's content id.</summary>
        public ContentId NpcId { get; private set; }

        /// <summary>Once a frame. Whether there is a new talk; the first reading only remembers which was the last.</summary>
        public bool Read()
        {
            if (!_last.TryGetSingleton<LastTalk>(out var last))
            {
                return false;
            }

            bool isNew = _hasRead && last.Number != Number;
            _hasRead = true;
            Number = last.Number;
            if (isNew)
            {
                Character = last.Character;
                Npc = last.Npc;
                NpcId = _entityManager.HasComponent<Npc>(Npc) ? _entityManager.GetComponentData<Npc>(Npc).DefinitionId : default;
            }

            return isNew;
        }

        /// <summary>Whether they can still talk: the character lives, its group is watched, and it stands near enough.</summary>
        public bool IsGoingOn()
        {
            return _watched.IsLivingMember(Character) && _reach.CanTalk(Character, Npc);
        }
    }
}
