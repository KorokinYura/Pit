using Pit.Commands;
using Pit.UI.Menu;
using Pit.UI.Settings;

namespace Pit.App
{
    /// <summary>
    /// The settings window's ways out of the game (decision 69), to the desktop and to the main menu. Each saves first and
    /// goes only when the save worked or the session never saves; a failed save keeps the game open, and the session posts
    /// the message that says so, with the same way out without saving and Stay. The quit's own save is then skipped: no tick passed since this one.
    /// </summary>
    public sealed class GameExit : IGameExit
    {
        private readonly SaveSession _session;
        private readonly IAppQuit _quit;
        private readonly IGameFlow _flow;

        public GameExit(SaveSession session, IAppQuit quit, IGameFlow flow)
        {
            _session = session;
            _quit = quit;
            _flow = flow;
        }

        public void SaveAndQuit()
        {
            if (_session.TrySave(SaveNoticeExit.Quit))
            {
                _quit.Quit();
            }
        }

        public void QuitWithoutSaving()
        {
            _session.StopSaving();
            _quit.Quit();
        }

        public void SaveAndLeave()
        {
            if (_session.TrySave(SaveNoticeExit.Menu))
            {
                _flow.LeaveToMenu();
            }
        }

        public void LeaveWithoutSaving()
        {
            // Not left: the game goes on, and so does its saving.
            if (_flow.LeaveToMenu())
            {
                _session.StopSaving();
            }
        }
    }
}
