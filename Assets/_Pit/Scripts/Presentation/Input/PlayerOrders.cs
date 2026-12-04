using Pit.Presentation.Follow;
using Pit.Presentation.Map;
using Pit.Presentation.Units;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.Presentation.Input
{
    /// <summary>
    /// Turns the player's input in the world into selection, camera moves and orders for the selected character. Reads
    /// the newest tick's state (picking, the selected character's position); every order goes out as a request.
    /// </summary>
    public sealed class PlayerOrders
    {
        private readonly WorldPointer _pointer;
        private readonly IPointerOverUi _ui;
        private readonly Selection _selection;
        private readonly CharacterOrders _orders;
        private readonly CameraRig _camera;
        private readonly UnitViews _units;
        private readonly IsoProjection _projection;
        private readonly PresentationConfig _config;
        private Entity _steered;
        private bool _isPanning;

        public PlayerOrders(WorldPointer pointer, IPointerOverUi ui, Selection selection, CharacterOrders orders, CameraRig camera, UnitViews units, IsoProjection projection, PresentationConfig config)
        {
            _pointer = pointer;
            _ui = ui;
            _selection = selection;
            _orders = orders;
            _camera = camera;
            _units = units;
            _projection = projection;
            _config = config;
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

        /// <summary>
        /// The arrow keys, every frame. While a direction is held, each new tick walks the selected character
        /// <see cref="PresentationConfig.SteerDistance"/> ahead of its newest position in that screen direction; letting
        /// go (or selecting another character while a key is held) walks the steered character to where it is, which
        /// stops it. Orders go out only on a frame after a new tick: input runs before the simulation in Update, so the
        /// last steer move has been handled by then and the stop is alone in its tick (of several moves for one character
        /// in one tick, the simulation keeps one by its content, which could be the steer move). A direction held again
        /// before that tick replaces the pending stop with a new steer move. A character on autobattle is not steered, and
        /// one switched to autobattle while a key is held gets no stop: autobattle owns it.
        /// </summary>
        public void Steer(Vector2 screenDirection, bool isNewTick)
        {
            if (!isNewTick)
            {
                return;
            }

            var walker = Entity.Null;
            var target = float2.zero;
            if (screenDirection != Vector2.zero && _orders.TakesOrders(_selection.Selected) && TryGetPosition(_selection.Selected, out var start))
            {
                walker = _selection.Selected;
                target = start + _projection.ToLocalDirection(screenDirection) * _config.SteerDistance;
            }

            if (_steered != Entity.Null && _steered != walker && TryGetPosition(_steered, out var stop))
            {
                _orders.MoveTo(_steered, stop);
            }

            if (walker != Entity.Null)
            {
                _orders.MoveTo(walker, target);
            }

            _steered = walker;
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

        /// <summary>A unit's position as of the newest tick, local to the watched location; false when it isn't drawn.</summary>
        private bool TryGetPosition(Entity unit, out float2 localPosition)
        {
            localPosition = default;
            if (unit == Entity.Null)
            {
                return false;
            }

            foreach (var visible in _units.Visible)
            {
                if (visible.Entity == unit)
                {
                    localPosition = visible.LocalPosition;
                    return true;
                }
            }

            return false;
        }
    }
}
