using UnityEngine;

namespace Pit.UI.Common
{
    /// <summary>What a drag comes from: the bottom bar or a window.</summary>
    public interface IDragSource
    {
        /// <summary>False calls the drag off: the source no longer shows what is dragged, or may not give it.</summary>
        bool IsStillValid { get; }

        /// <summary>Whether an object under the pointer is the source's own.</summary>
        bool IsOver(GameObject hovered);

        /// <summary>The drag is over; after the target heard of the drop.</summary>
        void Ended(in DragPayload payload, DragEnd end);
    }
}
