using Pit.UI.Menu;

namespace Pit.Tests.Support
{
    /// <summary>An application that never closes: it counts how often it was asked to.</summary>
    public sealed class CountingQuit : IAppQuit
    {
        public int Quits { get; private set; }

        public void Quit()
        {
            Quits++;
        }
    }
}
