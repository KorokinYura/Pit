using Pit.UI.Settings;
using UnityEngine;

namespace Pit.App
{
    /// <summary>
    /// How the settings window leaves the game (decision 69): Save and quit saves through the session and quits only when
    /// that worked (Task 24 tells a failed save); Quit without saving turns the quit's save off first. In the editor
    /// quitting leaves Play Mode.
    /// </summary>
    public sealed class GameExit : IGameExit
    {
        private readonly SaveSession _session;

        public GameExit(SaveSession session)
        {
            _session = session;
        }

        public void SaveAndQuit()
        {
            if (_session.TrySave())
            {
                Quit();
            }
        }

        public void QuitWithoutSaving()
        {
            _session.StopSaving();
            Quit();
        }

        private void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.ExitPlaymode();
#else
            Application.Quit();
#endif
        }
    }
}
