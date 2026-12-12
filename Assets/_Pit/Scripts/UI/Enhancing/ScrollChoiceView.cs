using Pit.UI.Common;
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

        /// <summary>For a pooled window's next opening: nothing shown, not chosen.</summary>
        public void Forget()
        {
            BagSlot = 0;
            Slot.Forget();
            Selected.enabled = false;
        }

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
