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
        [Tooltip("Over a slot that can't be used; its icon and background are drawn grey then.")]
        public Image Dim = null!;
        [Tooltip("Over the frame: the light running round a looped slot, or a switched-on toggle's ring.")]
        public Image Light = null!;
        [Tooltip("The padlock of a locked slot.")]
        public Image Lock = null!;
        [Tooltip("The check mark of a recipe the player knows, at the bottom right.")]
        public Image Known = null!;
        [Tooltip("Over the frame of a slot that would take what is dragged, or whose skill is being aimed.")]
        public Image Lit = null!;
        [Tooltip("A stack's count, at the top left.")]
        public TMP_Text Count = null!;
        [Tooltip("An enhanced item's +N, at the bottom left.")]
        public TMP_Text Level = null!;
        public TMP_Text Hotkey = null!;
        public PixelText CountPixels = null!;
        public PixelText LevelPixels = null!;
        public PixelText HotkeyPixels = null!;

        // What the count's and the level's texts say: an item's +N, else a skill's N (0: none).
        private int _count = SlotLook.NoCount;
        private int _level;
        private int _skillLevel;
        // The look of a dimmed slot's icon and background, and whether they have it.
        private DimmedLook _dimmed;
        private bool _isIconGrey;
        // The two reasons to be lit, each with its own beginning and end.
        private bool _isDropTarget;
        private bool _isAimed;

        public Action<PointerEventData.InputButton>? Clicked { get; set; }

        /// <summary>
        /// Whether the last click continued a double click on this view, for a <see cref="Clicked"/> that must not happen
        /// twice: another item may stand in the view by then.
        /// </summary>
        public bool IsRepeatedClick { get; private set; }

        /// <summary>A left click with Shift held, its own gesture: it is not a <see cref="Clicked"/>. Without it such a click is an ordinary one.</summary>
        public Action? ShiftClicked { get; set; }

        /// <summary>A right click with Shift held, its own gesture: it is not a <see cref="Clicked"/>. Without it such a click is an ordinary right click.</summary>
        public Action? ShiftRightClicked { get; set; }

        /// <summary>Whether Shift is held now; set with <see cref="ShiftClicked"/> or <see cref="ShiftRightClicked"/>.</summary>
        public Func<bool>? IsShiftHeld { get; set; }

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
            Dim.color = config.DimmedSlotColor;
            _dimmed = new DimmedLook(config);
            Count.color = config.DigitColor;
            Level.color = config.DigitColor;
            Hotkey.color = config.HotkeyColor;
            CountPixels.Ring(config.TextShadowColor);
            LevelPixels.Ring(config.TextShadowColor);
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
            SetGrey(look.IsDimmed);
            SetShown(Lock, look.IsLocked);
            SetShown(Known, look.IsKnown);
            SetShown(Count, look.Count != SlotLook.NoCount);
            if (look.Count != _count)
            {
                _count = look.Count;
                Count.SetText("{0}", _count);
            }

            // An item's +N, else a skill's N, in the same corner.
            int skillLevel = look.Level > 0 ? 0 : look.SkillLevel;
            SetShown(Level, look.Level > 0 || skillLevel > 0);
            if (look.Level != _level || skillLevel != _skillLevel)
            {
                _level = look.Level;
                _skillLevel = skillLevel;
                if (_level > 0)
                {
                    Level.SetText("+{0}", _level);
                }
                else if (_skillLevel > 0)
                {
                    Level.SetText("{0}", _skillLevel);
                }
            }
        }

        /// <summary>For a pooled window's next opening: its cached texts as when made, not lit.</summary>
        public void Forget()
        {
            _count = SlotLook.NoCount;
            _level = 0;
            _skillLevel = 0;
            ShowLit(false);
            ShowAimed(false);
        }

        /// <summary>One frame of the running light, or a toggle's ring; null for none.</summary>
        public void ShowLight(Sprite? light)
        {
            SetShown(Light, light != null);
            if (light != null)
            {
                Light.sprite = light;
            }
        }

        /// <summary>Whether it would take what is dragged.</summary>
        public void ShowLit(bool isLit)
        {
            _isDropTarget = isLit;
            DrawLit();
        }

        /// <summary>Whether its skill is being aimed: the same frame as a drop target's, whichever of the two lasts longer.</summary>
        public void ShowAimed(bool isAimed)
        {
            _isAimed = isAimed;
            DrawLit();
        }

        public void OnPointerClick(PointerEventData pointer)
        {
            IsRepeatedClick = pointer.clickCount > 1;
            if (pointer.button == PointerEventData.InputButton.Left && ShiftClicked != null && IsShiftHeld != null && IsShiftHeld())
            {
                ShiftClicked();
                return;
            }

            if (pointer.button == PointerEventData.InputButton.Right && ShiftRightClicked != null && IsShiftHeld != null && IsShiftHeld())
            {
                ShiftRightClicked();
                return;
            }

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

        private void DrawLit()
        {
            SetShown(Lit, _isDropTarget || _isAimed);
        }

        /// <summary>A dimmed slot's look, one for every slot: its icon and its background (tinted by role) grey under the dark overlay.</summary>
        private void SetGrey(bool isGrey)
        {
            if (isGrey == _isIconGrey)
            {
                return;
            }

            _isIconGrey = isGrey;
            _dimmed.Grey(Icon, isGrey);
            _dimmed.Grey(Back, isGrey);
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
