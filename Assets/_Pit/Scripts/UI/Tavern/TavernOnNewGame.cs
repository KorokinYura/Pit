using Pit.Commands;
using Pit.Presentation.Input;
using Pit.Presentation.Map;
using Pit.Presentation.Roster;
using Pit.UI.Windowing;

namespace Pit.UI.Tavern
{
    /// <summary>
    /// The first hire of a new game (decision 54, for now; the game's start will differ later): once each time a game is entered, on the first
    /// frame where the load is done (player commands no longer wait for it) and did not leave the save unread, the view is
    /// the hub view, no character exists at all, no modal window is open (the save message is one) and no save message
    /// waits to be shown (a broken save is told before the tavern, decision 68), it opens the tavern window on Hire, then
    /// latches. A frame after the load that sees a character latches it too, without opening, so a game with characters
    /// stops checking. Closed, the window does not open again by itself. Synced by <see cref="UiLoop"/> after the roster's
    /// read (PresentationLoop) and before the windows' refresh.
    /// </summary>
    public sealed class TavernOnNewGame
    {
        private readonly LoadStatus _load;
        private readonly RosterReader _roster;
        private readonly WatchedLocation _watched;
        private readonly Controls _controls;
        private readonly WindowStack _windows;
        private readonly SaveNotices _notices;
        private bool _isDone;

        public TavernOnNewGame(LoadStatus load, RosterReader roster, WatchedLocation watched, Controls controls, WindowStack windows, SaveNotices notices)
        {
            _load = load;
            _notices = notices;
            _roster = roster;
            _watched = watched;
            _controls = controls;
            _windows = windows;
        }

        public void Sync()
        {
            if (_isDone || !_load.IsDone)
            {
                return;
            }

            if (_load.HasFailed)
            {
                // A save left on disk unread: the tavern never opens by itself in this run.
                _isDone = true;
                return;
            }

            if (_roster.Snapshot.Value.CharacterCount > 0)
            {
                // Not a new game: the check latches, so a game with characters stops checking.
                _isDone = true;
                return;
            }

            if (!_watched.IsHub || _controls.IsModal || _notices.IsPending || !_windows.CanOpen(WindowId.Tavern))
            {
                return;
            }

            _isDone = true;
            if (_windows.Open(WindowId.Tavern) is IOpensOnTab window)
            {
                window.ShowOpeningTab();
            }
        }
    }
}
