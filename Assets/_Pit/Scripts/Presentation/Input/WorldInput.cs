using System;
using Pit.Presentation.Units;
using UnityEngine;
using VContainer.Unity;

namespace Pit.Presentation.Input
{
    /// <summary>
    /// Reads the World input actions once per frame in Update and forwards them to <see cref="PlayerOrders"/>; the
    /// requests it leads to are handled on the next tick. Polled, never from action callbacks: whether the pointer is
    /// over the UI is only known in Update.
    /// </summary>
    public sealed class WorldInput : IStartable, ITickable, IDisposable
    {
        private readonly PlayerOrders _orders;
        private readonly TickClock _clock;
        private PitControls? _controls;
        private Vector2 _lastPoint;

        public WorldInput(PlayerOrders orders, TickClock clock)
        {
            _orders = orders;
            _clock = clock;
        }

        public void Start()
        {
            // Created here, not in the constructor: building the container doesn't start the input.
            _controls = new PitControls();
            _controls.World.Enable();
        }

        public void Tick()
        {
            if (_controls == null)
            {
                return;
            }

            var actions = _controls.World;
            var point = actions.Point.ReadValue<Vector2>();
            if (actions.Click.WasPerformedThisFrame())
            {
                _orders.Click(point);
            }

            // The clock was read by last frame's presentation loop, so each new tick steers once, in the frame after it.
            _orders.Steer(actions.Steer.ReadValue<Vector2>(), _clock.IsNewTick);
            if (actions.ToggleAuto.WasPerformedThisFrame())
            {
                _orders.ToggleAuto();
            }

            float scroll = actions.Zoom.ReadValue<float>();
            if (scroll != 0f)
            {
                _orders.Zoom(scroll);
            }

            if (actions.Pan.WasPressedThisFrame())
            {
                _orders.BeginPan();
            }
            else if (actions.Pan.IsPressed())
            {
                _orders.Pan(point - _lastPoint);
            }

            if (actions.Follow.WasPerformedThisFrame())
            {
                _orders.Follow();
            }

            _lastPoint = point;
        }

        public void Dispose()
        {
            if (_controls == null)
            {
                return;
            }

            _controls.World.Disable();
            _controls.Dispose();
            _controls = null;
        }
    }
}
