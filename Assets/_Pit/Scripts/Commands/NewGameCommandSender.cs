using Pit.Sim.Content;
using Pit.Sim.Roster;
using Unity.Collections;

namespace Pit.Commands
{
    public sealed class NewGameCommandSender : INewGameCommandSender
    {
        private readonly SimRequestWriter _writer;

        public NewGameCommandSender(SimRequestWriter writer)
        {
            _writer = writer;
        }

        public void StartGame(in FixedString64Bytes name, ContentId classId, in Appearance look)
        {
            _writer.Write(new StartGameRequest { Name = name, ClassId = classId, Look = look });
        }
    }
}
