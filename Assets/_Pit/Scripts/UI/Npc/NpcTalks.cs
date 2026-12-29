using Pit.Presentation.Roster;
using Pit.UI.Windowing;

namespace Pit.UI.Npc
{
    /// <summary>Opens the NPC's window on a new talk of the watched group, while the two can still talk and the NPC has something to say.</summary>
    public sealed class NpcTalks
    {
        private readonly NpcTalk _talk;
        private readonly NpcQuests _quests;
        private readonly WindowStack _windows;

        public NpcTalks(NpcTalk talk, NpcQuests quests, WindowStack windows)
        {
            _talk = talk;
            _quests = quests;
            _windows = windows;
        }

        /// <summary>Every frame, after the quests' read and before the windows' refresh. An open window takes the new talk over by itself.</summary>
        public void Sync()
        {
            if (_talk.Read() && _talk.IsGoingOn() && _quests.TryFind(_talk.NpcId, out _))
            {
                _windows.TryOpen(WindowId.Npc);
            }
        }
    }
}
