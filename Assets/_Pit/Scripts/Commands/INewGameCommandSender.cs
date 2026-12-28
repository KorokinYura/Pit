using Pit.Sim.Content;
using Pit.Sim.Roster;
using Unity.Collections;

namespace Pit.Commands
{
    /// <summary>Begins a new game; an invalid start, or one of a game that has begun, comes back as a CommandRejectedEvent.</summary>
    public interface INewGameCommandSender
    {
        /// <summary>The first character, alone in its group, goes to the game's first location, which is watched.</summary>
        void StartGame(in FixedString64Bytes name, ContentId classId, in Appearance look);
    }
}
