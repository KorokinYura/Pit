using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Pit.UI.Common
{
    /// <summary>Tells its owner when the pointer comes over it, also during a drag.</summary>
    public sealed class HoverArea : MonoBehaviour, IPointerEnterHandler
    {
        public Action? Entered { get; set; }

        public void OnPointerEnter(PointerEventData pointer)
        {
            Entered?.Invoke();
        }
    }
}
