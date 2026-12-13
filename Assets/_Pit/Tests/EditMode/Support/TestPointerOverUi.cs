using Pit.Presentation.Input;

namespace Pit.Tests.Support
{
    /// <summary>The pointer is over the UI exactly while a test says so.</summary>
    public sealed class TestPointerOverUi : IPointerOverUi
    {
        public bool IsOver { get; set; }

        public bool IsPointerOverUi()
        {
            return IsOver;
        }
    }
}
