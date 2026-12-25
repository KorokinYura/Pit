using Pit.Presentation.Settings;
using UnityEngine.InputSystem;

namespace Pit.Presentation.Input
{
    /// <summary>
    /// Left Alt over the field. It shows the field's details (the names of the loot) while it is held, and after a tap of it
    /// until the next tap (<see cref="IsShown"/>); the health bars of <see cref="HealthBarDisplay.KeyOnly"/> only while it is
    /// held (<see cref="IsHeld"/>). A tap is a release within <see cref="PresentationConfig.DetailsTapSeconds"/> with no other key
    /// or mouse button down meanwhile, so Alt+Enter or Alt+Shift switches nothing. Alt pressed while the player types or a
    /// modal popup is open is not the field's (<see cref="Controls.IsPressed"/>), and a hold ends without a tap when one of
    /// them, or another window, takes the keyboard. Off at each start and not saved.
    /// </summary>
    public sealed class FieldDetails
    {
        private readonly Controls _controls;
        private readonly IScreen _screen;
        private readonly PresentationConfig _config;
        // A window that never had the keyboard (a batchmode run) loses none.
        private bool _wasFocused;
        private float _focusedAt = float.NegativeInfinity;
        private float _heldSince;
        // The press may still turn out to be a tap.
        private bool _isTap;
        private bool _isToggled;

        public FieldDetails(Controls controls, IScreen screen, PresentationConfig config)
        {
            _controls = controls;
            _screen = screen;
            _config = config;
            _wasFocused = screen.IsFocused;
        }

        /// <summary>As of this frame's <see cref="Sync"/>; polled by what draws the details.</summary>
        public bool IsShown { get; private set; }

        /// <summary>
        /// The field's hold of left Alt, whatever a tap switched on: from a press until its release, or until typing, a modal
        /// popup or another window takes the keyboard; as of this frame's <see cref="Sync"/>.
        /// </summary>
        public bool IsHeld { get; private set; }

        /// <summary>Once per frame, before what draws the details.</summary>
        /// <param name="realTime">Seconds of real time, so a tap is as long at any game speed.</param>
        public void Sync(float realTime)
        {
            bool isFocused = _screen.IsFocused;
            bool isLost = _wasFocused && !isFocused;
            if (isFocused && !_wasFocused)
            {
                _focusedAt = realTime;
            }

            _wasFocused = isFocused;
            if (_controls.Actions == null)
            {
                return;
            }

            // The input system releases every key of a window that lost the keyboard: that release is no tap. Only a new
            // press starts a hold, so none is left over after coming back.
            if (isLost || _controls.IsTyping || _controls.IsModal)
            {
                IsHeld = false;
            }
            else
            {
                FollowKey(_controls.Actions.World.Details, realTime);
            }

            IsShown = IsHeld || _isToggled;
        }

        private void FollowKey(InputAction key, float realTime)
        {
            if (_controls.IsPressed(key))
            {
                IsHeld = true;
                _heldSince = realTime;
                // An Alt still down when the window got the keyboard back (Alt+Esc) reads as pressed right after.
                _isTap = realTime - _focusedAt > _config.DetailsTapSeconds;
            }

            if (!IsHeld)
            {
                return;
            }

            // Asked only while it matters: it looks at every key.
            _isTap = _isTap && realTime - _heldSince <= _config.DetailsTapSeconds && !_controls.IsAnotherDown(key);
            if (key.IsPressed())
            {
                return;
            }

            IsHeld = false;
            if (_isTap)
            {
                _isToggled = !_isToggled;
            }
        }
    }
}
