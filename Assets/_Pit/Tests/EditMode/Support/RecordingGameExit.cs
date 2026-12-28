using Pit.UI.Settings;

namespace Pit.Tests.Support
{
    /// <summary>A way out of the game that quits and leaves nothing: it counts what it was asked.</summary>
    public sealed class RecordingGameExit : IGameExit
    {
        public int SaveAndQuits { get; private set; }

        public int QuitsWithoutSaving { get; private set; }

        public void SaveAndQuit()
        {
            SaveAndQuits++;
        }

        public void QuitWithoutSaving()
        {
            QuitsWithoutSaving++;
        }

        public int SaveAndLeaves { get; private set; }

        public int LeavesWithoutSaving { get; private set; }

        public void SaveAndLeave()
        {
            SaveAndLeaves++;
        }

        public void LeaveWithoutSaving()
        {
            LeavesWithoutSaving++;
        }
    }
}
