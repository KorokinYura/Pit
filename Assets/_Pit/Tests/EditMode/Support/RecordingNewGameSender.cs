using System.Collections.Generic;
using Pit.Commands;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Unity.Collections;

namespace Pit.Tests.Support
{
    /// <summary>An <see cref="INewGameCommandSender"/> that only writes down what it was asked to send, in order.</summary>
    public sealed class RecordingNewGameSender : INewGameCommandSender
    {
        public List<StartGameRequest> Starts { get; } = new List<StartGameRequest>();

        public void StartGame(in FixedString64Bytes name, ContentId classId, in Appearance look)
        {
            Starts.Add(new StartGameRequest { Name = name, ClassId = classId, Look = look });
        }
    }
}
