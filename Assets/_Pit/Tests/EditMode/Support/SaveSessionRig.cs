using Pit.App;
using Pit.Commands;
using Pit.Presentation.Settings;
using Pit.Save;

namespace Pit.Tests.Support
{
    /// <summary>What a save session needs besides its world and its saves, as the game registers them, and the session made over them.</summary>
    public sealed class SaveSessionRig
    {
        public const string Folder = "saves";

        public LoadStatus Status { get; } = new LoadStatus();

        public SaveNotices Notices { get; } = new SaveNotices();

        public GameSettings Settings { get; } = TestSettings.Make();

        public TestSaveClock Clock { get; } = new TestSaveClock();

        public SaveSession Create(SimTestWorld sim, ISaveService saves, SimRequestWriter? requests = null, bool isNewGame = false)
        {
            return new SaveSession(sim.World, saves, requests ?? new SimRequestWriter(sim.World), Status, Notices, Settings, Clock, Folder, isNewGame);
        }
    }
}
