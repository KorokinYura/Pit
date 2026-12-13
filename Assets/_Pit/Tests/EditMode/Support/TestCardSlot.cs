using Pit.UI.Common;
using UnityEngine;

namespace Pit.Tests.Support
{
    /// <summary>A slot an item card is opened for.</summary>
    public sealed class TestCardSlot : ICardSlot
    {
        public TestCardSlot(Component slot)
        {
            Rect = (RectTransform)slot.transform;
        }

        public RectTransform Rect { get; }

        public ShownItem Item { get; set; }

        public bool CanLock { get; set; } = true;

        public string ShiftTarget { get; set; } = "";

        /// <summary>How many times its lock was clicked.</summary>
        public int Toggles { get; private set; }

        public void ToggleLock()
        {
            Toggles++;
        }
    }
}
