using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Pit.UI.Common
{
    /// <summary>Tells its owner when the pointer comes over it and leaves it, also during a drag.</summary>
    public sealed class HoverArea : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public Action? Entered { get; set; }

        public Action? Left { get; set; }

        public void OnPointerEnter(PointerEventData pointer)
        {
            Entered?.Invoke();
        }

        public void OnPointerExit(PointerEventData pointer)
        {
            Left?.Invoke();
        }
    }
}
