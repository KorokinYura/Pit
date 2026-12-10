using Pit.Presentation.Follow;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.Presentation.Input
{
    /// <summary>
    /// Turns the player's input in the world into selection, camera moves and orders for the selected character. Reads
    /// the newest tick's state (picking); every order goes out as a request.
    /// </summary>
    public sealed class PlayerOrders
    {
        private readonly WorldPointer _pointer;
        private readonly IPointerOverUi _ui;
        private readonly Selection _selection;
        private readonly CharacterOrders _orders;
        private readonly CameraRig _camera;
        private bool _isPanning;

        public PlayerOrders(WorldPointer pointer, IPointerOverUi ui, Selection selection, CharacterOrders orders, CameraRig camera)
        {
            _pointer = pointer;
            _ui = ui;
            _selection = selection;
            _orders = orders;
            _camera = camera;
        }

        /// <summary>
        /// A left click: an own character is selected (and the camera follows it again), the ground walks the selected
        /// character there, an enemy is attacked by it, unless it is on autobattle (<see cref="CharacterOrders"/>). Over
        /// the UI, off the map or with nothing selected: nothing.
        /// </summary>
        public void Click(Vector2 screenPosition)
        {
            if (_ui.IsPointerOverUi())
            {
                return;
            }

            var hit = _pointer.Pick(screenPosition);
            if (hit.Kind == PointerHitKind.OwnCharacter)
            {
                if (_selection.TrySelect(hit.Unit))
                {
                    _camera.Follow();
                }

                return;
            }

            var character = _selection.Selected;
            if (character == Entity.Null)
            {
                return;
            }

            if (hit.Kind == PointerHitKind.Ground)
            {
                _orders.MoveTo(character, hit.LocalPosition);
            }
            else if (hit.Kind == PointerHitKind.Enemy)
            {
                _orders.Attack(character, hit.Unit);
            }
        }

        /// <summary>Switches the selected character between autobattle and manual control.</summary>
        public void ToggleAuto()
        {
            var character = _selection.Selected;
            if (character == Entity.Null)
            {
                return;
            }

            _orders.ToggleAuto(character);
        }

        /// <summary>One zoom step per wheel event, whatever its size: forward (positive) zooms in, back zooms out.</summary>
        public void Zoom(float scroll)
        {
            if (scroll == 0f || _ui.IsPointerOverUi())
            {
                return;
            }

            _camera.Zoom(-math.sign(scroll));
        }

        /// <summary>A middle-button drag starts: it pans unless it started over the UI, until the button is let go.</summary>
        public void BeginPan()
        {
            _isPanning = !_ui.IsPointerOverUi();
        }

        /// <summary>The pointer moved this many pixels during the drag started by the last <see cref="BeginPan"/>.</summary>
        public void Pan(Vector2 screenDelta)
        {
            if (!_isPanning || screenDelta == Vector2.zero)
            {
                return;
            }

            _camera.Pan(screenDelta);
        }

        /// <summary>The camera follows the selected character again.</summary>
        public void Follow()
        {
            _camera.Follow();
        }
    }
}
