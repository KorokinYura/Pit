using System;
using Pit.Commands;
using Pit.Presentation.Settings;
using Pit.UI.Windowing;
using Unity.Entities;

namespace Pit.UI.Settings
{
    /// <summary>
    /// The settings window in the game, a free one (decision 60): the settings (<see cref="SettingsEdits"/>) and the ways out
    /// of the game. Save and quit and Save and leave to menu ask the game's exit, one of them once a frame, and don't speak
    /// of saving while the session can't save (<see cref="LoadStatus.CanSave"/>).
    /// </summary>
    public sealed class SettingsController : IWindow
    {
        private readonly SettingsView _view;
        private readonly SettingsEdits _edits;
        private readonly LoadStatus _load;
        private bool _hasLeft;

        public SettingsController(SettingsView view, SettingsCatalog catalog, SettingsPage page, GameSettings settings, ISettingsStore store, IGameExit exit, LoadStatus load)
        {
            _view = view;
            _load = load;
            _edits = new SettingsEdits(view, catalog, page, settings, store);
            view.QuitClicked = () => Leave(exit.SaveAndQuit);
            view.LeaveClicked = () => Leave(exit.SaveAndLeave);
        }

        public WindowId Id => WindowId.Settings;

        public WindowKind Kind => WindowKind.Free;

        public Entity Character => Entity.Null;

        /// <summary>Draws the settings and the exits' labels; only what changed is written.</summary>
        public void Refresh(float now)
        {
            _hasLeft = false;
            _edits.Refresh();
            // A session that never saves (SaveSession: an unread save, a repaired one not copied) only leaves.
            _view.DrawExits(_load.CanSave);
        }

        public void Close()
        {
        }

        private void Leave(Action leave)
        {
            if (_hasLeft)
            {
                return;
            }

            _hasLeft = true;
            leave();
        }
    }
}
