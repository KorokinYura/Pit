using Pit.Presentation.Roster;

namespace Pit.UI.TopBar
{
    /// <summary>The top bar: every frame, after the roster's read, it draws the gold and the characters in groups of the limit.</summary>
    public sealed class TopBarController
    {
        private readonly TopBarView _view;
        private readonly RosterReader _roster;

        public TopBarController(TopBarView view, RosterReader roster)
        {
            _view = view;
            _roster = roster;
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
