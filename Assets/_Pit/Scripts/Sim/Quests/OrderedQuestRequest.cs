using System;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Unity.Entities;

namespace Pit.Sim.Quests
{
    /// <summary>
    /// A take or a claim in handling order: by the quest's id, then by the character's PersistentId, one without a character last;
    /// never by entity index (guidelines 4.2).
    /// </summary>
    internal struct OrderedQuestRequest : IComparable<OrderedQuestRequest>
    {
        public ContentId QuestId;
        public Entity Character;
        private readonly ulong _characterId;

        public OrderedQuestRequest(ContentId questId, Entity character, ComponentLookup<PersistentId> persistentIds)
        {
            QuestId = questId;
            Character = character;
            _characterId = persistentIds.HasComponent(character) ? persistentIds[character].Value : ulong.MaxValue;
        }

        public int CompareTo(OrderedQuestRequest other)
        {
            int order = QuestId.Value.CompareTo(other.QuestId.Value);
            return order != 0 ? order : _characterId.CompareTo(other._characterId);
        }
    }
}
