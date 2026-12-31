using System.Collections.Generic;
using Pit.Sim.Content;

namespace Pit.Presentation.Roster
{
    /// <summary>What a quest asks and gives, copied from the content blob when it is read (QuestsReader).</summary>
    public sealed class QuestFacts
    {
        private readonly List<QuestObjective> _objectives;
        private readonly List<QuestReward> _rewardItems;
        private readonly List<ContentId> _opensLocations;

        public QuestFacts(ContentId id, bool isRepeatable, IEnumerable<QuestObjective> objectives, int rewardGold, IEnumerable<QuestReward> rewardItems, int rewardSlots, ContentId giver = default, bool isTraining = false, IEnumerable<ContentId>? opensLocations = null, int rewardFreeHires = 0, int requiredLevel = 0, ContentId giverLocation = default, ContentId requires = default)
        {
            Id = id;
            IsRepeatable = isRepeatable;
            _objectives = new List<QuestObjective>(objectives);
            RewardGold = rewardGold;
            _rewardItems = new List<QuestReward>(rewardItems);
            RewardSlots = rewardSlots;
            RewardFreeHires = rewardFreeHires;
            Giver = giver;
            GiverLocation = giverLocation;
            RequiredLevel = requiredLevel;
            Requires = requires;
            IsTraining = isTraining;
            _opensLocations = new List<ContentId>(opensLocations ?? new ContentId[0]);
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

        /// <summary>The hires that cost nothing it adds.</summary>
        public int RewardFreeHires { get; }

        /// <summary>Opened by its claim, in the quest's order.</summary>
        public IReadOnlyList<ContentId> OpensLocations => _opensLocations;

        /// <summary>The NPC it is taken from and claimed at; none for a quest of the board.</summary>
        public ContentId Giver { get; }

        /// <summary>The location the giver stands in; none in the village and for a quest of the board.</summary>
        public ContentId GiverLocation { get; }

        /// <summary>The level the player's highest character must have before it can be taken; 0 for none.</summary>
        public int RequiredLevel { get; }

        /// <summary>The quest that has to be completed before it can be taken; none for none.</summary>
        public ContentId Requires { get; }

        /// <summary>A step of the training; it can't be abandoned.</summary>
        public bool IsTraining { get; }
    }
}
