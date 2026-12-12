using System;
using Pit.UI.Common;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Pit.UI.BottomBar
{
    /// <summary>
    /// The toggle that locks the skill bar's layout: a padlock that tells its owner about the pointer. It decides nothing.
    /// </summary>
    public sealed class LayoutLock : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private const string ClosedName = "Skill bar locked";
        private const string ClosedDescription = "Slots can't be moved or cleared. Click to unlock.";
        private const string OpenName = "Skill bar unlocked";
        private const string OpenDescription = "Drag a slot to move it, to swap it with another, or off the bar to clear it. Click to lock.";

        public Padlock Padlock = null!;

        private bool _isClosed;

        /// <summary>The pointer came over it (true) or left it (false).</summary>
        public Action<bool>? Hovered { get; set; }

        public RectTransform Rect => (RectTransform)transform;

        /// <summary>The tooltip's name.</summary>
        public string Name => _isClosed ? ClosedName : OpenName;

        /// <summary>The tooltip's description.</summary>
        public string Description => _isClosed ? ClosedDescription : OpenDescription;

        public void Show(bool isClosed)
        {
            _isClosed = isClosed;
            Padlock.Show(isClosed);
        }

        public void OnPointerEnter(PointerEventData pointer)
        {
            Hovered?.Invoke(true);
        }

        public void OnPointerExit(PointerEventData pointer)
        {
            Hovered?.Invoke(false);
        }
    }
}
