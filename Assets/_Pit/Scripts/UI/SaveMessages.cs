using Pit.Commands;
using Pit.Presentation.Input;
using Pit.UI.Common;

namespace Pit.UI
{
    /// <summary>
    /// Shows the save session's notices (decision 68), one at a time in the order posted: the next waits while the message
    /// is open, a modal popup is (a question), a drag is on or a text field has the keyboard. Synced by <see cref="UiLoop"/>
    /// before <see cref="NewGame.NewGameScreen"/>, so a broken save's message is up before a new game's creation screen could open.
    /// </summary>
    public sealed class SaveMessages
    {
        private readonly SaveNotices _notices;
        private readonly MessageDialog _dialog;
        private readonly Controls _controls;
        private readonly UiDrag _drag;

        public SaveMessages(SaveNotices notices, MessageDialog dialog, Controls controls, UiDrag drag)
        {
            _notices = notices;
            _dialog = dialog;
            _controls = controls;
            _drag = drag;
        }

        public void Sync()
        {
            _dialog.Sync();
            if (_dialog.IsOpen || !_notices.IsPending || _controls.IsModal || _drag.IsOn || _controls.IsTyping)
            {
                return;
            }

            if (_notices.TryTake(out var notice))
            {
                _dialog.Show(notice);
            }
        }
    }
}
