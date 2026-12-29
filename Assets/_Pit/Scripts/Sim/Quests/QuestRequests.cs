using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Quests
{
    // Each request lives on its own entity and is destroyed by the system that handles it.

    /// <summary>Takes a quest into the quest log with zero progress.</summary>
    public struct TakeQuestRequest : IComponentData
    {
        public ContentId QuestId;
        /// <summary>Who stands beside the NPC that gives it; not read for a quest without a giver.</summary>
        public Entity Character;
    }

    /// <summary>Drops an active quest; its progress is lost.</summary>
    public struct AbandonQuestRequest : IComponentData
    {
        public ContentId QuestId;
    }

    /// <summary>Claims a finished active quest: takes its brought items from the stash and hands out its rewards.</summary>
    public struct TurnInQuestRequest : IComponentData
    {
        public ContentId QuestId;
        /// <summary>Who stands beside the NPC that gave it and gets the reward items; not read for a quest without a giver.</summary>
        public Entity Character;
    }
}
