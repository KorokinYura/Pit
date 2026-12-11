using System.Text;
using UnityEngine;

namespace Pit.UI.Common
{
    /// <summary>
    /// The one item card: the details of the item in a clicked slot, beside it, with a padlock where the slot can be locked.
    /// It closes on a press elsewhere (which still does what it does), on Esc, when the screen changes, and when its slot
    /// holds something else or is gone. The slot's tooltip doesn't show meanwhile.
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
        // The canvas it was placed on.
        private Vector2 _canvasSize;
        private float _canvasScale;

        public bool IsOpen => _slot != null;

        private RectTransform Canvas => (RectTransform)transform.parent;

        /// <summary>Once, before it is shown.</summary>
        public void Attach(UiConfig config, Tooltip tooltip, ItemText text)
        {
            _tooltip = tooltip;
            _text = text;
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

        /// <summary>The pointer pressed an object, or none.</summary>
        public void OnPressed(GameObject? pressed)
        {
            if (pressed == null || !pressed.transform.IsChildOf(transform))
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

            if (!IsCurrent(_slot) || Canvas.rect.size != _canvasSize || Canvas.localScale.x != _canvasScale)
            {
                TryClose();
            }
            else if (!_slot.Item.Equals(_item))
            {
                Draw(_slot.Item);
            }
        }

        private void Draw(in ShownItem item)
        {
            _item = item;
            Lock.Show(item.IsLocked);
            // Without the tooltip's hints of what a click does.
            _text.WriteBody(_body, new ShownItem(item.Id, item.Instance, item.Level, item.IsLocked));
            Box.ShowAside(_slot!.Rect, _text.NameOf(item), _text.ColorOf(item), _body);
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

        private bool IsCurrent(ICardSlot slot)
        {
            return slot.Rect != null && slot.Rect.gameObject.activeInHierarchy && slot.Item.IsSameItemAs(_item);
        }
    }
}
