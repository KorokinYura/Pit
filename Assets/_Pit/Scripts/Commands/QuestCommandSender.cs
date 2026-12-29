using Pit.Sim.Content;
using Pit.Sim.Quests;
using Unity.Entities;

namespace Pit.Commands
{
    public sealed class QuestCommandSender : IQuestCommandSender
    {
        private readonly SimRequestWriter _writer;

        public QuestCommandSender(SimRequestWriter writer)
        {
            _writer = writer;
        }

        public void Take(ContentId questId, Entity character = default)
        {
            _writer.Write(new TakeQuestRequest { QuestId = questId, Character = character });
        }

        public void Abandon(ContentId questId)
        {
            _writer.Write(new AbandonQuestRequest { QuestId = questId });
        }

        public void TurnIn(ContentId questId, Entity character = default)
        {
            _writer.Write(new TurnInQuestRequest { QuestId = questId, Character = character });
        }
    }
}
