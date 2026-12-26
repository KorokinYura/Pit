using Pit.Commands;
using Pit.Presentation.Input;
using Pit.Presentation.Stats;
using Pit.Presentation.Units;
using Pit.UI.Common;
using Pit.UI.Windowing;
using Unity.Entities;
using UnityEngine;

namespace Pit.UI.Stats
{
    /// <summary>
    /// A character's stats window, with its settings. A slider the player moved keeps its thumb
    /// until the world shows the value; otherwise it follows the world. So does a check box, which takes no second click before a
    /// tick handled the first.
    /// </summary>
    public sealed class StatsController : IWindow
    {
        private const float MaxPercent = 100f;

        private readonly StatsView _view;
        private readonly StatsReader _stats;
        private readonly TickClock _clock;
        private readonly HealThresholdEdits _heal;
        private readonly ManaThresholdEdits _mana;
        private readonly SearchRadiusEdits _search;
        private readonly ICharacterCommandSender _commands;
        // The basic attack setting asked for: whether to hold back.
        private readonly TickHold<bool> _heldBackAsked;
        // The auto-attack setting asked for: whether it is on.
        private readonly TickHold<bool> _autoAttackAsked;

        public StatsController(StatsView view, Entity character, StatsReader stats, TickClock clock, HealThresholdEdits heal, ManaThresholdEdits mana, SearchRadiusEdits search, ICharacterCommandSender commands)
        {
            _view = view;
            Character = character;
            _stats = stats;
            _clock = clock;
            _heal = heal;
            _mana = mana;
            _search = search;
            _commands = commands;
            _heldBackAsked = new TickHold<bool>(clock);
            _autoAttackAsked = new TickHold<bool>(clock);
            Draw();
            view.Heal.Moved = percent => heal.Want(character, Mathf.RoundToInt(percent));
            view.Mana.Moved = percent => mana.Want(character, Mathf.RoundToInt(percent));
            view.Search.Moved = radius => search.Want(character, radius);
            view.BasicAttackClicked = SwitchBasicAttack;
            view.AutoAttackClicked = SwitchAutoAttack;
        }

        public WindowId Id => WindowId.Stats;

        public WindowKind Kind => WindowKind.Character;

        public Entity Character { get; }

        public void Refresh(float now)
        {
            Draw();
        }

        public void Close()
        {
        }

        private void SwitchBasicAttack()
        {
            if (_heldBackAsked.IsAny)
            {
                return;
            }

            bool isHeldBack = !_stats.Snapshot.Value.HoldsBackBasicAttack;
            _commands.SetBasicAttackUse(Character, isHeldBack);
            _heldBackAsked.Hold(isHeldBack);
            Draw();
        }

        private void SwitchAutoAttack()
        {
            if (_autoAttackAsked.IsAny)
            {
                return;
            }

            bool isOn = !_stats.Snapshot.Value.AutoAttacks;
            _commands.SetAutoAttack(Character, isOn);
            _autoAttackAsked.Hold(isOn);
            Draw();
        }

        private void Draw()
        {
            _stats.Read();
            _view.Draw(_stats.Snapshot);
            var stats = _stats.Snapshot.Value;
            if (!_heal.IsEditing(Character, _clock.Tick))
            {
                _view.Heal.Show(stats.HealPercent, 0f, MaxPercent);
            }

            if (!_mana.IsEditing(Character, _clock.Tick))
            {
                _view.Mana.Show(stats.ManaPercent, 0f, MaxPercent);
            }

            if (!_search.IsEditing(Character, _clock.Tick))
            {
                _view.Search.Show(stats.SearchRadius, stats.MinSearchRadius, stats.MaxSearchRadius);
            }

            bool isHeldBack = _heldBackAsked.IsAny ? _heldBackAsked.IsHeld(true) : stats.HoldsBackBasicAttack;
            bool isAutoAttackOn = _autoAttackAsked.IsAny ? _autoAttackAsked.IsHeld(true) : stats.AutoAttacks;
            _view.ShowCheckBoxes(!isHeldBack, isAutoAttackOn);
        }
    }
}
