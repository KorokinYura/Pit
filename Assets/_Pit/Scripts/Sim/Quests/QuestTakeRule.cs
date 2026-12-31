using Pit.Sim.Content;
using Pit.Sim.Core;
using Unity.Entities;

namespace Pit.Sim.Quests
{
    /// <summary>
    /// Whether a quest can be taken now, over the quest log's buffers and the config: an unknown quest, one already taken,
    /// a one-time quest completed before, a retired one (but for the next of a retired chain begun before), one whose required quest is not completed,
    /// one whose level no character has, and a full log are refused, in that order. TakeQuestSystem and the quests window's read (QuestsReader) ask this one call, so the window offers only
    /// what the simulation takes; AbandonQuestSystem and TurnInQuestSystem find a taken quest with it. The buffers are
    /// read when asked, so a quest added to them since is seen.
    /// </summary>
    public readonly struct QuestTakeRule
    {
        private readonly DynamicBuffer<ActiveQuest> _active;
        private readonly DynamicBuffer<CompletedQuest> _completed;
        private readonly int _maxActive;

        public QuestTakeRule(DynamicBuffer<ActiveQuest> active, DynamicBuffer<CompletedQuest> completed, in SimConfig config)
        {
            _active = active;
            _completed = completed;
            _maxActive = config.MaxActiveQuests;
        }

        /// <param name="highestLevel">The player's highest character's (HighestLevel).</param>
        public QuestTake Check(ContentId questId, int highestLevel, ref ContentBlob content)
        {
            int questIndex = content.FindQuest(questId);
            if (questIndex < 0)
            {
                return QuestTake.Unknown;
            }

            ref var quest = ref content.Quests[questIndex];
            if (IsTaken(questId))
            {
                return QuestTake.Taken;
            }

            if (!quest.IsRepeatable && IsCompleted(questId))
            {
                return QuestTake.Completed;
            }

            if (quest.IsRetired && !FollowsRetired(ref quest, ref content))
            {
                return QuestTake.Retired;
            }

            if (!quest.RequiredQuestId.IsNone && !IsCompleted(quest.RequiredQuestId))
            {
                return QuestTake.NeedsQuest;
            }

            if (highestLevel < quest.RequiredLevel)
            {
                return QuestTake.NeedsLevel;
            }

            return _active.Length >= _maxActive ? QuestTake.LogFull : QuestTake.Allowed;
        }

        /// <summary>Whether the quest it requires is a retired one, and completed.</summary>
        private bool FollowsRetired(ref QuestBlob quest, ref ContentBlob content)
        {
            int required = content.FindQuest(quest.RequiredQuestId);
            return required >= 0 && content.Quests[required].IsRetired && IsCompleted(quest.RequiredQuestId);
        }

        public bool IsTaken(ContentId questId)
        {
            return IndexOf(questId) >= 0;
        }

        /// <summary>The quest's place among the taken ones, or -1 when it is not taken.</summary>
        public int IndexOf(ContentId questId)
        {
            for (int i = 0; i < _active.Length; i++)
            {
                if (_active[i].QuestId == questId)
                {
                    return i;
                }
            }

            return -1;
        }

        public bool IsCompleted(ContentId questId)
        {
            for (int i = 0; i < _completed.Length; i++)
            {
                if (_completed[i].QuestId == questId)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
