using UnityEngine;

namespace Pit.UI.Common
{
    /// <summary>The slot an <see cref="ItemCard"/> is about.</summary>
    public interface ICardSlot
    {
        /// <summary>Destroyed or inactive with its window.</summary>
        RectTransform Rect { get; }

        /// <summary>What it holds now; none once it is empty or its window closed.</summary>
        ShownItem Item { get; }

        /// <summary>Whether the card has a padlock.</summary>
        bool CanLock { get; }

        /// <summary>
        /// Where a Shift+click sends the item ("the stash", "Aldric's bag"), which the card's hint names; empty for nowhere. Read
        /// every frame while the card is open, so that the hint follows it: a kept string, not a new one each time.
        /// </summary>
        string ShiftTarget { get; }

        /// <summary>The padlock was clicked; the slot still holds what the card shows.</summary>
        void ToggleLock();
    }
}
