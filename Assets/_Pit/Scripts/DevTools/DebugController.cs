using Pit.Commands;
using Pit.Presentation.Follow;
using Pit.Presentation.Map;
using Pit.Presentation.Roster;
using Pit.Presentation.Units;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.UI.Windowing;
using Unity.Entities;

namespace Pit.DevTools
{
    /// <summary>
    /// An open Debug window: every frame it draws the tick, the speed, the rejected commands and which tools can be used
    /// now, from what the presentation read; a click acts through Quick start, the game's speed and the dev command sender,
    /// when the tool can still be used.
    /// </summary>
    public sealed class DebugController : IWindow
    {
        // Why a control is off, as its tooltip says it; On while it is not.
        private const string On = "";
        private const string Running = "Running.";
        private const string AlreadyOut = "The watched group is already out.";
        private const string NoLocation = "Watch a location.";
        private const string NoEnemies = "No enemies here.";
        private const string NobodySelected = "Select a character.";

        private readonly DebugView _view;
        private readonly QuickStart _quickStart;
        private readonly GameSpeed _speed;
        private readonly RejectionLog _rejections;
        private readonly TickClock _clock;
        private readonly WatchedLocation _watched;
        private readonly Selection _selection;
        private readonly UnitViews _units;
        private readonly RosterReader _roster;
        private readonly IDevCommandSender _commands;

        public DebugController(DebugView view, DevToolsConfig config, QuickStart quickStart, GameSpeed speed, RejectionLog rejections, TickClock clock, WatchedLocation watched, Selection selection, UnitViews units, RosterReader roster, IDevCommandSender commands)
        {
            _view = view;
            _quickStart = quickStart;
            _speed = speed;
            _rejections = rejections;
            _clock = clock;
            _watched = watched;
            _selection = selection;
            _units = units;
            _roster = roster;
            _commands = commands;
            view.QuickStartAsked = StartQuickly;
            view.SpeedChosen = index => _speed.Choose(config.Speeds[index]);
            view.GoldAsked = _commands.GiveGold;
            view.KillAsked = KillEnemies;
            view.HealAsked = HealGroup;
        }

        public WindowId Id => WindowId.Debug;

        public WindowKind Kind => WindowKind.Free;

        public Entity Character => Entity.Null;

        public void Refresh(float now)
        {
            _view.DrawTick(_clock.Tick);
            _view.DrawQuickStart(WhyNoQuickStart());
            _view.DrawSpeed(_speed.Chosen);
            _view.DrawKill(WhyNoKill());
            _view.DrawHeal(WhyNoHeal(out _));
            _view.DrawRejections(_rejections.Lines, _rejections.Version);
        }

        public void Close()
        {
        }

        private void StartQuickly()
        {
            _quickStart.Start();
            // Off at once, not only at the next refresh.
            _view.DrawQuickStart(WhyNoQuickStart());
        }

        /// <summary>The kills are the selected character's (in a location always a living member there); nobody's when none is selected.</summary>
        private void KillEnemies()
        {
            if (WhyNoKill() == On)
            {
                _commands.KillEnemies(_watched.Group, _selection.Selected);
            }
        }

        private void HealGroup()
        {
            if (WhyNoHeal(out var group) == On)
            {
                _commands.HealGroup(group);
            }
        }

        private string WhyNoQuickStart()
        {
            return _quickStart.IsRunning ? Running : _watched.IsLocation ? AlreadyOut : On;
        }

        private string WhyNoKill()
        {
            return !_watched.IsLocation ? NoLocation : HasEnemies() ? On : NoEnemies;
        }

        private string WhyNoHeal(out Entity group)
        {
            group = Entity.Null;
            var selected = _selection.Selected;
            if (selected == Entity.Null)
            {
                return NobodySelected;
            }

            var roster = _roster.Snapshot.Value;
            if (!roster.TryFindMember(selected, out var found, out _) || found.IsInHub)
            {
                return TestToolRefusals.GroupInVillage;
            }

            group = found.Group;
            return IsWhole(roster, found) ? TestToolRefusals.EveryoneWhole : On;
        }

        private bool HasEnemies()
        {
            var visible = _units.Visible;
            for (int i = 0; i < visible.Count; i++)
            {
                if (visible[i].Team == TeamKind.Enemies)
                {
                    return true;
                }
            }

            return false;
        }

        private bool IsWhole(RosterSnapshot roster, in RosterGroup group)
        {
            for (int i = 0; i < group.MemberCount; i++)
            {
                var member = roster.MemberOf(group, i);
                if (member.IsDead || member.Health < member.MaxHealth)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
