using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Pit.UI.Common
{
    /// <summary>Tells its owner that a left-button drag was let go over it.</summary>
    public sealed class DropArea : MonoBehaviour, IDropHandler
    {
        public Action? Dropped { get; set; }

        public void OnDrop(PointerEventData pointer)
        {
            if (pointer.button == PointerEventData.InputButton.Left)
            {
                Dropped?.Invoke();
            }
        }
    }
}
