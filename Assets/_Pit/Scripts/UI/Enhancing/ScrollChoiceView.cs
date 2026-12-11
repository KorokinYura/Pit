using Pit.UI.Inventory;
using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.Enhancing
{
    /// <summary>One of the scrolls the enhancement window offers.</summary>
    public sealed class ScrollChoiceView : MonoBehaviour
    {
        public ItemSlotView Slot = null!;
        [Tooltip("Over the frame of the chosen one.")]
        public Image Selected = null!;

        /// <summary>The bag's slot it shows.</summary>
        public int BagSlot { get; private set; }

        public void Show(in OfferedScroll scroll, bool isChosen)
        {
            BagSlot = scroll.Slot;
            Slot.Show(scroll.Item);
            if (Selected.enabled != isChosen)
            {
                Selected.enabled = isChosen;
            }
        }
    }
}
