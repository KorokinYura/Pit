using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Roster;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.AI
{
    /// <summary>
    /// Who reached whom or what an approach order led to in one update of CharacterDecisionSystem: an event for each talk, the one
    /// of the watched group that LastTalk keeps, and one request a group for a passage. Costs nothing in a tick without one.
    /// </summary>
    internal struct Arrivals
    {
        private EntityCommandBuffer _commands;
        private NativeList<Entity> _leaving;
        private TalkedEvent _kept;
        private ulong _keptId;

        public readonly bool IsEmpty => !_commands.IsCreated;

        /// <param name="characterId">The character's PersistentId: of the watched group the smallest one's talk is kept.</param>
        /// <param name="isWatched">Its group is the observed one: the window opens for no other, so no other's talk may take the place of its.</param>
        public void AddTalk(Entity character, ulong characterId, bool isWatched, Entity npc)
        {
            Begin();
            var talk = new TalkedEvent { Character = character, Npc = npc };
            var entity = _commands.CreateEntity();
            _commands.AddComponent(entity, talk);
            _commands.AddComponent<SimEvent>(entity);
            if (isWatched && characterId < _keptId)
            {
                _kept = talk;
                _keptId = characterId;
            }
        }

        /// <summary>The group goes through the passage in the next tick; the first of its members to arrive decides which.</summary>
        /// <param name="isWayHome">It leads to the hub: the group is recalled.</param>
        public void AddPassage(Entity group, Entity passage, bool isWayHome)
        {
            Begin();
            if (_leaving.Contains(group))
            {
                return;
            }

            _leaving.Add(group);
            var request = _commands.CreateEntity();
            if (isWayHome)
            {
                _commands.AddComponent(request, new RecallGroupRequest { Group = group });
            }
            else
            {
                _commands.AddComponent(request, new UsePassageRequest { Group = group, Passage = passage });
            }
        }

        /// <summary>Writes the kept talk, if there is one, and makes the events and requests; call only when it is not empty.</summary>
        public void Playback(EntityManager entities, ref LastTalk last)
        {
            if (_keptId != ulong.MaxValue)
            {
                last.Number++;
                last.Character = _kept.Character;
                last.Npc = _kept.Npc;
            }

            _commands.Playback(entities);
            _commands.Dispose();
            _leaving.Dispose();
        }

        private void Begin()
        {
            if (IsEmpty)
            {
                _commands = new EntityCommandBuffer(Allocator.Temp);
                _leaving = new NativeList<Entity>(2, Allocator.Temp);
                _keptId = ulong.MaxValue;
            }
        }
    }
}
