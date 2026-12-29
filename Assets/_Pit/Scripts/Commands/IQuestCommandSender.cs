using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Commands
{
    /// <summary>Quest log commands; invalid ones come back as CommandRejectedEvents.</summary>
    public interface IQuestCommandSender
    {
        /// <param name="character">Who stands beside the NPC that gives the quest; Entity.Null for a quest without a giver.</param>
        void Take(ContentId questId, Entity character = default);

        /// <summary>Drops an active quest; its progress is lost.</summary>
        void Abandon(ContentId questId);

        /// <summary>Claims a finished quest: takes its brought items from the stash and hands out its rewards.</summary>
        /// <param name="character">Who stands beside the NPC that gave the quest and gets the reward items; Entity.Null for a quest without a giver.</param>
        void TurnIn(ContentId questId, Entity character = default);
    }
}
