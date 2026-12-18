using Pit.Presentation.Input;
using Pit.Presentation.Roster;
using Pit.UI.Windowing;

namespace Pit.UI.TopBar
{
    /// <summary>
    /// The top bar: every frame, after the roster's read, it draws the gold and the characters in groups of the limit. Its
    /// gear toggles the settings window as a window's key does (decision 60), and its tooltip names Esc's key.
    /// </summary>
    public sealed class TopBarController
    {
        private readonly TopBarView _view;
        private readonly RosterReader _roster;
        private readonly Controls _controls;
        private readonly KeyNames _keys;

        public TopBarController(TopBarView view, RosterReader roster, WindowStack windows, Controls controls, KeyNames keys)
        {
            _view = view;
            _roster = roster;
            _controls = controls;
            _keys = keys;
            view.GearClicked = () => windows.Toggle(WindowId.Settings);
        }

        /// <summary>Once the input has started: the key that opens the settings with no window open, in the gear's tooltip.</summary>
        public void NameKeys()
        {
            if (_controls.Actions != null)
            {
                _view.NameKey(_keys.Of(_controls.Actions.Ui.CloseWindow));
            }
        }

        /// <summary>Every frame, after the presentation.</summary>
        public void Refresh()
        {
            var roster = _roster.Snapshot.Value;
            _view.DrawGold(roster.Gold);
            _view.DrawCharacters(roster.ActiveCount, roster.ActiveLimit);
        }
    }
}
