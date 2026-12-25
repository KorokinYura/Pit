using Pit.Presentation.Settings;

namespace Pit.Presentation.Input
{
    /// <summary>
    /// Whether the field shows its details (the names of the loot, and the health bars of
    /// <see cref="HealthBarDisplay.KeyOnly"/>): only while left Alt is held. Alt pressed while the player types or a modal
    /// popup is open is not the field's (<see cref="Controls.IsPressed"/>), and a hold ends when one of them, or another
    /// window, takes the keyboard.
    /// </summary>
    public sealed class FieldDetails
    {
        private readonly Controls _controls;
        private readonly IScreen _screen;
        // A window that never had the keyboard (a batchmode run) loses none.
        private bool _wasFocused;

        public FieldDetails(Controls controls, IScreen screen)
        {
            _controls = controls;
            _screen = screen;
            _wasFocused = screen.IsFocused;
        }

        /// <summary>As of this frame's <see cref="Sync"/>; polled by what draws the details.</summary>
        public bool IsShown { get; private set; }

        /// <summary>Once per frame, before what draws the details.</summary>
        public void Sync()
        {
            bool isFocused = _screen.IsFocused;
            bool isLost = _wasFocused && !isFocused;
            _wasFocused = isFocused;
            if (_controls.Actions == null)
            {
                return;
            }

            // Only a press starts a hold, so none is left over when the release was never seen. An Alt still down when the
            // window gets the keyboard back reads as a press.
            var key = _controls.Actions.World.Details;
            bool isTaken = isLost || _controls.IsTyping || _controls.IsModal;
            IsShown = !isTaken && key.IsPressed() && (IsShown || _controls.IsPressed(key));
        }
    }
}
