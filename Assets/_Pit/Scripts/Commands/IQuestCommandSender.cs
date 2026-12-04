using Pit.Sim.Content;

namespace Pit.Commands
{
    /// <summary>Quest log commands; invalid ones come back as CommandRejectedEvents.</summary>
    public interface IQuestCommandSender
    {
        void Take(ContentId questId);

        /// <summary>Drops an active quest; its progress is lost.</summary>
        void Abandon(ContentId questId);

        /// <summary>Claims a finished quest: takes its brought items from the stash and hands out its rewards.</summary>
        void TurnIn(ContentId questId);
    }
}
