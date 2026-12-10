using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Pit.UI.BottomBar
{
    /// <summary>
    /// The autobattle switch; the left and the right mouse button do the same. Not a uGUI Button, which reacts to the left
    /// one only; its frame and states are the <see cref="Control"/>'s.
    /// </summary>
    public sealed class AutoSwitch : MonoBehaviour, IPointerClickHandler
    {
        public Selectable Control = null!;
        public Image Glyph = null!;
        [Tooltip("The light running round the switch while autobattle is on.")]
        public Image Light = null!;
        public Sprite AutoGlyph = null!;
        public Sprite ManualGlyph = null!;

        public Action? Toggled { get; set; }

        public bool HasLight => Light.enabled;

        /// <param name="isUsable">A character is shown.</param>
        /// <param name="isAuto">It is on autobattle.</param>
        /// <param name="light">The light's frame now.</param>
        public void Show(bool isUsable, bool isAuto, Sprite light)
        {
            Control.interactable = isUsable;
            Glyph.sprite = isAuto ? AutoGlyph : ManualGlyph;
            Light.sprite = light;
            Light.enabled = isAuto;
        }

        public void ShowLight(Sprite frame)
        {
            Light.sprite = frame;
        }

        public void OnPointerClick(PointerEventData pointer)
        {
            bool isAccepted = pointer.button == PointerEventData.InputButton.Left || pointer.button == PointerEventData.InputButton.Right;
            if (isAccepted && Control.IsInteractable())
            {
                Toggled?.Invoke();
            }
        }
    }
}
