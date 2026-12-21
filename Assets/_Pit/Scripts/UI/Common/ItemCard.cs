using System.Text;
using UnityEngine;

namespace Pit.UI.Common
{
    /// <summary>
    /// The one item card: the details of the item in a clicked slot, beside it, with a padlock where the slot can be locked.
    /// It closes on a click on its slot, on a press elsewhere (which still does what it does), on Esc, when the screen
    /// changes, and when its slot moves (a bag scrolled under it), holds something else or is gone. The slot's tooltip
    /// doesn't show meanwhile. It is written again when its item changes, and for an item of no one's in a set when the
    /// selected character's set pieces change.
    /// </summary>
    public sealed class ItemCard : MonoBehaviour
    {
        public Tooltip Box = null!;
        public Padlock Lock = null!;
        [Tooltip("How much of the name's line the padlock takes.")]
        public float LockRoom;

        private readonly StringBuilder _body = new StringBuilder();
        private Tooltip _tooltip = null!;
        private ItemText _text = null!;
        private ICardSlot? _slot;
        private ShownItem _item;
        // The Shift+click line drawn, which follows a selection or a character leaving the hub.
        private string _shiftTarget = "";
        // The markup that colors the description.
        private string _descriptionColor = "";
        // The selected character's set pieces as drawn, for an item of no one's that counts them.
        private uint _selectedSets;
        // The canvas it was placed on, and the slot's place there.
        private Vector2 _canvasSize;
        private float _canvasScale;
        private Vector2 _slotPlace;

        public bool IsOpen => _slot != null;

        private RectTransform Canvas => (RectTransform)transform.parent;

        /// <summary>Once, before it is shown.</summary>
        public void Attach(UiConfig config, Tooltip tooltip, ItemText text)
        {
            _tooltip = tooltip;
            _text = text;
            _descriptionColor = $"<color=#{ColorUtility.ToHtmlStringRGBA(config.DescriptionColor)}>";
            Box.Attach(config);
            Lock.Control.onClick.AddListener(ToggleLock);
        }

        /// <summary>Shows a slot's item, in place of another's.</summary>
        public void Open(ICardSlot slot)
        {
            TryClose();
            if (slot.Item.IsNone)
            {
                return;
            }

            _slot = slot;
            _tooltip.Quiet = slot.Rect;
            Lock.gameObject.SetActive(slot.CanLock);
            Box.LeaveRoom(slot.CanLock ? LockRoom : 0f);
            _canvasSize = Canvas.rect.size;
            _canvasScale = Canvas.localScale.x;
            _slotPlace = PlaceOf(slot);
            Draw(slot.Item);
        }

        /// <summary>Closes it, as Esc does; false when it isn't open.</summary>
        public bool TryClose()
        {
            if (_slot == null)
            {
                return false;
            }

            _slot = null;
            _tooltip.Quiet = null;
            Box.Hide();
            return true;
        }

        /// <summary>Closes it when its slot is in a part of the interface, a window that closes; false when it isn't open there.</summary>
        public bool TryCloseIn(Transform part)
        {
            return _slot != null && _slot.Rect != null && _slot.Rect.IsChildOf(part) && TryClose();
        }

        /// <summary>What a click on a slot does: shows its item, or closes the card that shows it.</summary>
        public void Toggle(ICardSlot slot)
        {
            if (_slot == slot)
            {
                TryClose();
            }
            else
            {
                Open(slot);
            }
        }

        /// <summary>The pointer pressed an object, or none. A press on its own slot leaves it to the slot's click.</summary>
        public void OnPressed(GameObject? pressed)
        {
            if (pressed == null || !IsOn(pressed.transform))
            {
                TryClose();
            }
        }

        /// <summary>Every frame: follows its slot.</summary>
        public void Sync()
        {
            if (_slot == null)
            {
                return;
            }

            if (!IsCurrent(_slot) || PlaceOf(_slot) != _slotPlace || Canvas.rect.size != _canvasSize || Canvas.localScale.x != _canvasScale)
            {
                TryClose();
            }
            else if (!_slot.Item.Equals(_item) || _slot.ShiftTarget != _shiftTarget || (_text.CountsSelected(_item) && _text.SelectedSetsVersion != _selectedSets))
            {
                Draw(_slot.Item);
            }
        }

        private void Draw(in ShownItem item)
        {
            _item = item;
            _shiftTarget = _slot!.ShiftTarget;
            _selectedSets = _text.SelectedSetsVersion;
            Lock.Show(item.IsLocked);
            _text.WriteBody(_body, item, _descriptionColor, _shiftTarget);
            Box.ShowAside(_slot!.Rect, _text.NameOf(item), _text.ColorOf(item), _text.TypeOf(item.Id), _body);
        }

        private void ToggleLock()
        {
            if (_slot == null)
            {
                return;
            }

            if (IsCurrent(_slot))
            {
                _slot.ToggleLock();
            }
            else
            {
                TryClose();
            }
        }

        /// <summary>Where a slot is on the canvas.</summary>
        private Vector2 PlaceOf(ICardSlot slot)
        {
            return Canvas.InverseTransformPoint(slot.Rect.position);
        }

        /// <summary>Whether something is the card's, or its slot's.</summary>
        private bool IsOn(Transform part)
        {
            return part.IsChildOf(transform) || (_slot != null && _slot.Rect != null && part.IsChildOf(_slot.Rect));
        }

        private bool IsCurrent(ICardSlot slot)
        {
            return slot.Rect != null && slot.Rect.gameObject.activeInHierarchy && slot.Item.IsSameItemAs(_item);
        }
    }
}
