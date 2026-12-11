using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Pit.UI.Common
{
    /// <summary>
    /// One slot holding a skill or an item: it draws a <see cref="SlotLook"/> and tells its owner about clicks, hovering
    /// and drags. It decides nothing. The frame's hovered and pressed sprites are the <see cref="Control"/>'s.
    /// </summary>
    public sealed class SlotView : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler
    {
        [Tooltip("The frame is its one raycast target; no navigation, so no key presses it.")]
        public Selectable Control = null!;
        [Tooltip("The background under the icon, tinted.")]
        public Image Back = null!;
        public Image Icon = null!;
        [Tooltip("The dark part over a skill that cools down: a radial fill.")]
        public Image Cooldown = null!;
        [Tooltip("Over a slot that can't be used.")]
        public Image Dim = null!;
        [Tooltip("The light running round a looped slot.")]
        public Image Light = null!;
        [Tooltip("The padlock of a locked slot.")]
        public Image Lock = null!;
        [Tooltip("Over the frame of a slot that would take what is dragged.")]
        public Image Lit = null!;
        [Tooltip("The count, or an enhanced item's +N.")]
        public TMP_Text Count = null!;
        public TMP_Text Hotkey = null!;
        public PixelText CountPixels = null!;
        public PixelText HotkeyPixels = null!;

        // What the count's text says.
        private int _number = SlotLook.NoCount;
        private bool _isEnhanced;

        public Action<PointerEventData.InputButton>? Clicked { get; set; }

        /// <summary>The pointer came over the slot (true) or left it (false).</summary>
        public Action<bool>? Hovered { get; set; }

        /// <summary>A left-button drag started on this slot.</summary>
        public Action? DragStarted { get; set; }

        /// <summary>The drag's pointer moved to a screen point.</summary>
        public Action<Vector2>? DragMoved { get; set; }

        /// <summary>The drag ended over an object, or over none. After <see cref="Dropped"/> of the slot it ended on.</summary>
        public Action<GameObject?>? DragEnded { get; set; }

        /// <summary>A left-button drag was let go over this slot.</summary>
        public Action? Dropped { get; set; }

        /// <summary>When not, a press that moves stays an ordinary click.</summary>
        public bool IsDraggable { get; set; } = true;

        public bool HasLight => Light.enabled;

        public RectTransform Rect => (RectTransform)transform;

        /// <summary>Sets every color but the background's.</summary>
        public void Attach(UiConfig config)
        {
            Cooldown.color = config.CooldownColor;
            Dim.color = config.DimColor;
            Count.color = config.DigitColor;
            Hotkey.color = config.HotkeyColor;
            CountPixels.Ring(config.TextShadowColor);
            HotkeyPixels.Ring(config.TextShadowColor);
        }

        public void Show(in SlotLook look)
        {
            Back.color = look.Back;
            var icon = look.Icon != null ? look.Icon : look.Silhouette;
            SetShown(Icon, icon != null);
            if (icon != null)
            {
                Icon.sprite = icon;
            }

            SetShown(Cooldown, look.CooldownLeft > 0f);
            Cooldown.fillAmount = look.CooldownLeft;
            SetShown(Dim, look.IsDimmed);
            SetShown(Lock, look.IsLocked);
            bool isEnhanced = look.Level > 0;
            SetShown(Count, isEnhanced || look.Count != SlotLook.NoCount);
            int number = isEnhanced ? look.Level : look.Count;
            if (number != _number || isEnhanced != _isEnhanced)
            {
                _number = number;
                _isEnhanced = isEnhanced;
                Count.SetText(isEnhanced ? "+{0}" : "{0}", number);
            }
        }

        /// <summary>One frame of the running light; null for none.</summary>
        public void ShowLight(Sprite? frame)
        {
            SetShown(Light, frame != null);
            if (frame != null)
            {
                Light.sprite = frame;
            }
        }

        /// <summary>Whether it would take what is dragged.</summary>
        public void ShowLit(bool isLit)
        {
            SetShown(Lit, isLit);
        }

        public void OnPointerClick(PointerEventData pointer)
        {
            Clicked?.Invoke(pointer.button);
        }

        public void OnPointerEnter(PointerEventData pointer)
        {
            Hovered?.Invoke(true);
        }

        public void OnPointerExit(PointerEventData pointer)
        {
            Hovered?.Invoke(false);
        }

        public void OnBeginDrag(PointerEventData pointer)
        {
            if (!IsDraggable || pointer.button != PointerEventData.InputButton.Left)
            {
                return;
            }

            // Let go over the slot it started on (or that slot on another page), the drag would count as a click.
            pointer.eligibleForClick = false;
            DragStarted?.Invoke();
            DragMoved?.Invoke(pointer.position);
        }

        public void OnDrag(PointerEventData pointer)
        {
            if (pointer.button == PointerEventData.InputButton.Left)
            {
                DragMoved?.Invoke(pointer.position);
            }
        }

        public void OnEndDrag(PointerEventData pointer)
        {
            if (pointer.button == PointerEventData.InputButton.Left)
            {
                DragEnded?.Invoke(pointer.pointerCurrentRaycast.gameObject);
            }
        }

        public void OnDrop(PointerEventData pointer)
        {
            if (pointer.button == PointerEventData.InputButton.Left)
            {
                Dropped?.Invoke();
            }
        }

        private void SetShown(Behaviour part, bool isShown)
        {
            if (part.enabled != isShown)
            {
                part.enabled = isShown;
            }
        }
    }
}
