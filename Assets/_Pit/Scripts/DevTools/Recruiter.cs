using Pit.Commands;
using Pit.Presentation.Roster;
using Pit.Sim.Content;

namespace Pit.DevTools
{
    /// <summary>Hires test characters named "Hero N", N one past the number of characters hired so far.</summary>
    public sealed class Recruiter
    {
        private readonly RosterReader _roster;
        private readonly ISimCommandSender _commands;

        public Recruiter(RosterReader roster, ISimCommandSender commands)
        {
            _roster = roster;
            _commands = commands;
        }

        public void Hire(ContentId classId)
        {
            _commands.Hire($"Hero {_roster.Snapshot.Value.CharacterCount + 1}", classId);
        }
    }
}
