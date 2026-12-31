using System;
using Pit.Sim.Content;
using Pit.Sim.Quests;

namespace Pit.Presentation.Roster
{
    /// <summary>What a quest objective asks, as the content blob has it.</summary>
    public readonly struct QuestObjective : IEquatable<QuestObjective>
    {
        public readonly QuestObjectiveKind Kind;
        public readonly ContentId EnemyId;
        /// <summary>A Kill objective's location, None for anywhere, or a Visit's.</summary>
        public readonly ContentId LocationId;
        public readonly ContentId ItemId;
        /// <summary>A TalkTo objective's NPC.</summary>
        public readonly ContentId NpcId;
        /// <summary>Kills, items, hits, crafts, characters or the level asked; 1 for what is done or not.</summary>
        public readonly int Count;

        public QuestObjective(QuestObjectiveKind kind, ContentId enemyId, ContentId locationId, ContentId itemId, int count, ContentId npcId = default)
        {
            Kind = kind;
            EnemyId = enemyId;
            LocationId = locationId;
            ItemId = itemId;
            Count = count;
            NpcId = npcId;
        }

        public bool Equals(QuestObjective other) => Kind == other.Kind && EnemyId == other.EnemyId && LocationId == other.LocationId && ItemId == other.ItemId && NpcId == other.NpcId && Count == other.Count;

        public override bool Equals(object? obj) => obj is QuestObjective other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(Kind, EnemyId, LocationId, ItemId, NpcId, Count);
    }
}
