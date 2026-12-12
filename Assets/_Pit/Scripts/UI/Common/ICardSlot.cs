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

        /// <summary>The padlock was clicked; the slot still holds what the card shows.</summary>
        void ToggleLock();
    }
}
