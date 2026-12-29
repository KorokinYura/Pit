using Pit.Sim.Core;
using Pit.Sim.Locations;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.AI
{
    /// <summary>
    /// The talks of one update of CharacterDecisionSystem: an event for each, and the one of the watched group that LastTalk keeps.
    /// Costs nothing in a tick without one.
    /// </summary>
    internal struct Arrivals
    {
        private EntityCommandBuffer _events;
        private TalkedEvent _kept;
        private ulong _keptId;

        public readonly bool IsEmpty => !_events.IsCreated;

        /// <param name="characterId">The character's PersistentId: of the watched group the smallest one's talk is kept.</param>
        /// <param name="isWatched">Its group is the observed one: the window opens for no other, so no other's talk may take the place of its.</param>
        public void Add(Entity character, ulong characterId, bool isWatched, Entity npc)
        {
            if (IsEmpty)
            {
                _events = new EntityCommandBuffer(Allocator.Temp);
                _keptId = ulong.MaxValue;
            }

            var talk = new TalkedEvent { Character = character, Npc = npc };
            var entity = _events.CreateEntity();
            _events.AddComponent(entity, talk);
            _events.AddComponent<SimEvent>(entity);
            if (isWatched && characterId < _keptId)
            {
                _kept = talk;
                _keptId = characterId;
            }
        }

        /// <summary>Writes the kept talk, if there is one, and makes the events; call only when it is not empty.</summary>
        public void Playback(EntityManager entities, ref LastTalk last)
        {
            if (_keptId != ulong.MaxValue)
            {
                last.Number++;
                last.Character = _kept.Character;
                last.Npc = _kept.Npc;
            }

            _events.Playback(entities);
            _events.Dispose();
        }
    }
}
