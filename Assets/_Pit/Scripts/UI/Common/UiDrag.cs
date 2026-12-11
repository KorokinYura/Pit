using System.Collections.Generic;
using UnityEngine;

namespace Pit.UI.Common
{
    /// <summary>
    /// The interface's one drag: what is dragged follows the pointer, the targets that would take it are lit, and no
    /// tooltip shows. The views' drag and drop handlers drive it; it is called off when its source is no longer valid or
    /// the object it was dragged from is gone. A drag called off is over: the release that follows does nothing.
    /// </summary>
    public sealed class UiDrag
    {
        private readonly DragIcon _icon;
        private readonly Tooltip _tooltip;
        private readonly List<IDropTarget> _targets = new List<IDropTarget>();
        private IDragSource? _source;
        private GameObject? _origin;
        private DragPayload _payload;

        public UiDrag(DragIcon icon, Tooltip tooltip)
        {
            _icon = icon;
            _tooltip = tooltip;
        }

        public bool IsOn => _source != null;

        /// <summary>What is dragged; the default value while nothing is.</summary>
        public ref readonly DragPayload Payload => ref _payload;

        private bool IsValid => _source!.IsStillValid && _origin != null && _origin.activeInHierarchy;

        /// <summary>A target to be lit, until <see cref="Remove"/>.</summary>
        public void Add(IDropTarget target)
        {
            _targets.Add(target);
        }

        public void Remove(IDropTarget target)
        {
            _targets.Remove(target);
        }

        /// <summary>Drags an icon.</summary>
        /// <param name="origin">The object it is dragged from.</param>
        public void Start(IDragSource source, GameObject origin, in DragPayload payload, Sprite? icon)
        {
            Begin(source, origin, payload);
            _icon.Show(icon);
        }

        /// <summary>Drags a name.</summary>
        /// <param name="origin">The object it is dragged from.</param>
        public void Start(IDragSource source, GameObject origin, in DragPayload payload, string name)
        {
            Begin(source, origin, payload);
            _icon.Show(name);
        }

        /// <summary>The pointer went to a point of the screen.</summary>
        public void MoveTo(Vector2 point)
        {
            if (IsOn)
            {
                _icon.MoveTo(point);
            }
        }

        /// <summary>It was let go on a target.</summary>
        public void DropOn(IDropTarget target)
        {
            Sync();
            if (!IsOn)
            {
                return;
            }

            bool isTaken = target.Accepts(_payload);
            target.Drop(_payload);
            if (isTaken && IsOn)
            {
                End(DragEnd.Taken);
            }
        }

        /// <summary>The button was let go over an object, or over none; after <see cref="DropOn"/> of the target there.</summary>
        public void Release(GameObject? over)
        {
            Sync();
            if (IsOn)
            {
                End(over != null && _source!.IsOver(over) ? DragEnd.OverSource : DragEnd.Elsewhere);
            }
        }

        /// <summary>Calls the drag off, as Esc does; false when nothing is dragged.</summary>
        public bool TryCancel()
        {
            if (!IsOn)
            {
                return false;
            }

            End(DragEnd.Cancelled);
            return true;
        }

        /// <summary>Every frame: calls off a drag that is no longer valid, and lights the targets.</summary>
        public void Sync()
        {
            if (!IsOn)
            {
                return;
            }

            if (IsValid)
            {
                Light(true);
            }
            else
            {
                End(DragEnd.Cancelled);
            }
        }

        private void Begin(IDragSource source, GameObject origin, in DragPayload payload)
        {
            TryCancel();
            _source = source;
            _origin = origin;
            _payload = payload;
            _tooltip.IsSilent = true;
            Light(true);
        }

        private void End(DragEnd end)
        {
            var source = _source!;
            var payload = _payload;
            Light(false);
            _source = null;
            _origin = null;
            _payload = default;
            _icon.Hide();
            _tooltip.IsSilent = false;
            source.Ended(payload, end);
        }

        private void Light(bool isOn)
        {
            for (int i = 0; i < _targets.Count; i++)
            {
                _targets[i].Light(isOn && _targets[i].Accepts(_payload));
            }
        }
    }
}
