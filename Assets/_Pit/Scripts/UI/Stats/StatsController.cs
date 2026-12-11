using Pit.Presentation.Input;
using Pit.Presentation.Stats;
using Pit.Presentation.Units;
using Pit.UI.Windowing;
using Unity.Entities;
using UnityEngine;

namespace Pit.UI.Stats
{
    /// <summary>
    /// A character's stats window, with the two settings of its autobattle. A slider the player moved keeps its thumb
    /// until the world shows the value; otherwise it follows the world.
    /// </summary>
    public sealed class StatsController : IWindow
    {
        private const float MaxHealPercent = 100f;

        private readonly StatsView _view;
        private readonly StatsReader _stats;
        private readonly TickClock _clock;
        private readonly HealThresholdEdits _heal;
        private readonly SearchRadiusEdits _search;

        public StatsController(StatsView view, Entity character, StatsReader stats, TickClock clock, HealThresholdEdits heal, SearchRadiusEdits search)
        {
            _view = view;
            Character = character;
            _stats = stats;
            _clock = clock;
            _heal = heal;
            _search = search;
            Draw();
            view.Heal.Moved = percent => heal.Want(character, Mathf.RoundToInt(percent));
            view.Search.Moved = radius => search.Want(character, radius);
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

        private void Draw()
        {
            _stats.Read();
            _view.Draw(_stats.Snapshot);
            var stats = _stats.Snapshot.Value;
            if (!_heal.IsEditing(Character, _clock.Tick))
            {
                _view.Heal.Show(stats.HealPercent, 0f, MaxHealPercent);
            }

            if (!_search.IsEditing(Character, _clock.Tick))
            {
                _view.Search.Show(stats.SearchRadius, stats.MinSearchRadius, stats.MaxSearchRadius);
            }
        }
    }
}
