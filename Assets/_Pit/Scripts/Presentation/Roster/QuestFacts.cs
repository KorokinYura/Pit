using System.Collections.Generic;
using Pit.Sim.Content;

namespace Pit.Presentation.Roster
{
    /// <summary>What a quest asks and gives, copied from the content blob when it is read (QuestsReader).</summary>
    public sealed class QuestFacts
    {
        private readonly List<QuestObjective> _objectives;
        private readonly List<QuestReward> _rewardItems;

        public QuestFacts(ContentId id, bool isRepeatable, IEnumerable<QuestObjective> objectives, int rewardGold, IEnumerable<QuestReward> rewardItems, int rewardSlots, ContentId giver = default)
        {
            Id = id;
            IsRepeatable = isRepeatable;
            _objectives = new List<QuestObjective>(objectives);
            RewardGold = rewardGold;
            _rewardItems = new List<QuestReward>(rewardItems);
            RewardSlots = rewardSlots;
            Giver = giver;
        }

        public ContentId Id { get; }

        public bool IsRepeatable { get; }

        /// <summary>In the quest's order, at most ActiveQuest.MaxObjectives (the content build refuses more).</summary>
        public IReadOnlyList<QuestObjective> Objectives => _objectives;

        public int RewardGold { get; }

        /// <summary>In the quest's order.</summary>
        public IReadOnlyList<QuestReward> RewardItems => _rewardItems;

        /// <summary>The active character slots it adds.</summary>
        public int RewardSlots { get; }

        /// <summary>The NPC it is taken from and claimed at; none for a quest of the board.</summary>
        public ContentId Giver { get; }
    }
}
