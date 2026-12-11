using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Pit.UI.Common
{
    /// <summary>Tells its owner about a click of any button on it.</summary>
    public sealed class ClickArea : MonoBehaviour, IPointerClickHandler
    {
        public Action? Clicked { get; set; }

        public void OnPointerClick(PointerEventData pointer)
        {
            Clicked?.Invoke();
        }
    }
}
