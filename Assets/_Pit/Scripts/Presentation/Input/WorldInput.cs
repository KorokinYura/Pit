using UnityEngine;
using VContainer.Unity;

namespace Pit.Presentation.Input
{
    /// <summary>
    /// Reads the World input actions once per frame in Update and forwards them to <see cref="PlayerOrders"/>; the
    /// requests it leads to are handled on the next tick. Polled, never from action callbacks: whether the pointer is
    /// over the UI is only known in Update. The pointer's point is handed over every frame, so the hub view knows the
    /// building under it and an aimed skill the ground.
    /// </summary>
    public sealed class WorldInput : ITickable
    {
        private readonly PlayerOrders _orders;
        private readonly Controls _controls;
        private readonly Aiming _aiming;
        private Vector2 _lastPoint;

        public WorldInput(PlayerOrders orders, Controls controls, Aiming aiming)
        {
            _orders = orders;
            _controls = controls;
            _aiming = aiming;
        }

        public void Tick()
        {
            _aiming.Observe(Time.unscaledTime);
            if (_controls.Actions == null)
            {
                return;
            }

            var actions = _controls.Actions.World;
            var point = actions.Point.ReadValue<Vector2>();
            _orders.Hover(point);
            if (actions.Click.WasPerformedThisFrame())
            {
                _orders.Click(point);
            }

            if (actions.Order.WasPerformedThisFrame())
            {
                _orders.Order(point);
            }

            if (_controls.IsPressed(actions.ToggleAuto))
            {
                _orders.ToggleAuto();
            }

            if (_controls.IsPressed(actions.Stop))
            {
                _orders.Stop();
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

            if (_controls.IsPressed(actions.Follow))
            {
                _orders.Follow();
            }

            _lastPoint = point;
        }
    }
}
