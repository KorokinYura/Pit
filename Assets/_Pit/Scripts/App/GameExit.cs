using Pit.UI.Settings;

namespace Pit.App
{
    /// <summary>
    /// The settings window's way out of the game (decision 69). Save and quit saves first and quits only when the save
    /// worked or the session never saves; a failed save keeps the game open, and the session posts the message that says
    /// so, with Quit without saving and Stay. The quit's own save is then skipped: no tick passed since this one.
    /// </summary>
    public sealed class GameExit : IGameExit
    {
        private readonly SaveSession _session;
        private readonly IAppQuit _quit;

        public GameExit(SaveSession session, IAppQuit quit)
        {
            _session = session;
            _quit = quit;
        }

        public void SaveAndQuit()
        {
            if (_session.TrySave())
            {
                _quit.Quit();
            }
        }

        public void QuitWithoutSaving()
        {
            _session.StopSaving();
            _quit.Quit();
        }
    }
}
