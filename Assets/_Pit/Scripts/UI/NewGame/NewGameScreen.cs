using System;
using Pit.Commands;
using Pit.Presentation;
using Pit.Presentation.Input;
using Pit.Presentation.Map;
using Pit.Presentation.Roster;
using Pit.UI.Windowing;

namespace Pit.UI.NewGame
{
    /// <summary>
    /// When the creation screen is there. It opens on the first frame after the load is done in which the game has no
    /// character, no modal popup is open and no save message waits (a broken save is told first), also when the save could
    /// not be read: with no character nothing else can be done. The windows opened before it (the settings, while the save was
    /// loading) close with it. It closes, for good, once the first character is where the player can go on: the watched group
    /// in a location, or the hub open (a character hired by the dev tools), but not while the fade between places still shows
    /// the last one, or the closed village would be seen (<see cref="SwitchFade.HoldsMap"/>). A game that
    /// has a character after its load never opens it. While it is open the game's keys wait
    /// (<see cref="Controls.HasScreen"/>). Synced by <see cref="UiLoop"/> after the roster's read and the save's messages.
    /// </summary>
    public sealed class NewGameScreen : IDisposable
    {
        private readonly LoadStatus _load;
        private readonly RosterReader _roster;
        private readonly WatchedLocation _watched;
        private readonly SendableLocations _locations;
        private readonly Controls _controls;
        private readonly SaveNotices _notices;
        private readonly WindowStack _windows;
        private readonly SwitchFade _fade;
        private readonly NewGameFactory _factory;
        private readonly ViewDestroyer _destroyer;
        private NewGameController? _controller;
        private bool _isDone;

        public NewGameScreen(LoadStatus load, RosterReader roster, WatchedLocation watched, SendableLocations locations, Controls controls, SaveNotices notices, WindowStack windows, SwitchFade fade, NewGameFactory factory, ViewDestroyer destroyer)
        {
            _load = load;
            _roster = roster;
            _watched = watched;
            _locations = locations;
            _controls = controls;
            _notices = notices;
            _windows = windows;
            _fade = fade;
            _factory = factory;
            _destroyer = destroyer;
        }

        public bool IsOpen => View != null;

        /// <summary>The open screen's view; null while it is closed.</summary>
        public NewGameView? View { get; private set; }

        /// <param name="now">Unscaled, in seconds.</param>
        public void Sync(float now)
        {
            if (_isDone || !_load.IsDone)
            {
                return;
            }

            bool hasCharacter = _roster.Snapshot.Value.CharacterCount > 0;
            if (View == null)
            {
                if (hasCharacter)
                {
                    _isDone = true;
                    return;
                }

                if (_controls.IsModal || _notices.IsPending)
                {
                    return;
                }

                while (_windows.TryCloseFocused())
                {
                }

                View = _factory.CreateView();
                _controller = _factory.CreateController(View);
                _controls.OpenScreen();
            }

            if (hasCharacter && (_watched.IsLocation || _locations.IsHubOpen) && !_fade.HoldsMap)
            {
                _isDone = true;
                Close();
                return;
            }

            _controller!.Refresh(now);
        }

        public void Dispose()
        {
            if (IsOpen)
            {
                Close();
            }
        }

        private void Close()
        {
            _controls.CloseScreen();
            // On the way out of play the scene may have destroyed it already.
            if (View != null)
            {
                View.Leave();
                _destroyer.Destroy(View.gameObject);
            }

            View = null;
            _controller = null;
        }
    }
}
