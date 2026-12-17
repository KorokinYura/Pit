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
        /// <summary>A Kill objective's location; None for anywhere.</summary>
        public readonly ContentId LocationId;
        public readonly ContentId ItemId;
        /// <summary>Kills, items or the level asked.</summary>
        public readonly int Count;

        public QuestObjective(QuestObjectiveKind kind, ContentId enemyId, ContentId locationId, ContentId itemId, int count)
        {
            Kind = kind;
            EnemyId = enemyId;
            LocationId = locationId;
            ItemId = itemId;
            Count = count;
        }

        public bool Equals(QuestObjective other) => Kind == other.Kind && EnemyId == other.EnemyId && LocationId == other.LocationId && ItemId == other.ItemId && Count == other.Count;

        public override bool Equals(object? obj) => obj is QuestObjective other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(Kind, EnemyId, LocationId, ItemId, Count);
    }
}
