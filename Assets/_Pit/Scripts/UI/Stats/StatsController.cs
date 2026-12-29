using System;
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
    /// until the world shows the value; otherwise it follows the world. So does each check box, which takes no second click before
    /// a tick handled its first.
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
        // The settings asked for: whether each is on.
        private readonly TickHold<bool> _autoAttackAsked;
        private readonly TickHold<bool> _autoLootAsked;

        public StatsController(StatsView view, Entity character, StatsReader stats, TickClock clock, HealThresholdEdits heal, ManaThresholdEdits mana, SearchRadiusEdits search, ICharacterCommandSender commands)
        {
            _view = view;
            Character = character;
            _stats = stats;
            _clock = clock;
            _heal = heal;
            _mana = mana;
            _search = search;
            _autoAttackAsked = new TickHold<bool>(clock);
            _autoLootAsked = new TickHold<bool>(clock);
            Draw();
            view.Heal.Moved = percent => heal.Want(character, Mathf.RoundToInt(percent));
            view.Mana.Moved = percent => mana.Want(character, Mathf.RoundToInt(percent));
            view.Search.Moved = radius => search.Want(character, radius);
            view.AutoAttackClicked = () => Switch(_autoAttackAsked, !_stats.Snapshot.Value.AutoAttacks, commands.SetAutoAttack);
            view.AutoLootClicked = () => Switch(_autoLootAsked, !_stats.Snapshot.Value.AutoLoots, commands.SetAutoLoot);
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

        private void Switch(TickHold<bool> asked, bool isOn, Action<Entity, bool> send)
        {
            if (asked.IsAny)
            {
                return;
            }

            send(Character, isOn);
            asked.Hold(isOn);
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

            _view.ShowAutoAttack(IsShownOn(_autoAttackAsked, stats.AutoAttacks));
            _view.ShowAutoLoot(IsShownOn(_autoLootAsked, stats.AutoLoots));
        }

        private bool IsShownOn(TickHold<bool> asked, bool isOn)
        {
            return asked.IsAny ? asked.IsHeld(true) : isOn;
        }
    }
}
