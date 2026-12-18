using Pit.App;

namespace Pit.Tests.Support
{
    /// <summary>The save's clock, moved by the test.</summary>
    public sealed class TestSaveClock : ISaveClock
    {
        public float Now { get; set; }
    }
}
