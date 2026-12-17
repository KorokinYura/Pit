using System;
using Unity.Mathematics;

namespace Pit.Presentation.Roster
{
    /// <summary>A row of a quests window tab: the quest (its index in QuestsSnapshot.Quests) and its state there.</summary>
    public readonly struct QuestRow : IEquatable<QuestRow>
    {
        public readonly int Quest;
        public readonly QuestState State;
        /// <summary>A taken quest's live progress per objective (ActiveQuest.Progress, capped); zero on the other tabs.</summary>
        public readonly int4 Progress;

        public QuestRow(int quest, QuestState state, int4 progress)
        {
            Quest = quest;
            State = state;
            Progress = progress;
        }

        public bool Equals(QuestRow other) => Quest == other.Quest && State == other.State && Progress.Equals(other.Progress);

        public override bool Equals(object? obj) => obj is QuestRow other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(Quest, State, Progress);
    }
}
