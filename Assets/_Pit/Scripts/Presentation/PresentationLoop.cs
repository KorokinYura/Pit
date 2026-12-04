using Pit.Presentation.Loot;
using Pit.Presentation.Map;
using Pit.Presentation.Units;
using UnityEngine;
using VContainer.Unity;

namespace Pit.Presentation
{
    /// <summary>
    /// Drives the presentation once per frame, after the simulation's ticks of that frame (PreLateUpdate), in a fixed
    /// order: what is watched first, then what is drawn from it.
    /// </summary>
    public sealed class PresentationLoop : ILateTickable
    {
        private readonly WatchedLocation _watched;
        private readonly MapView _map;
        private readonly TickClock _clock;
        private readonly UnitViews _units;
        private readonly LootViews _loot;

        public PresentationLoop(WatchedLocation watched, MapView map, TickClock clock, UnitViews units, LootViews loot)
        {
            _watched = watched;
            _map = map;
            _clock = clock;
            _units = units;
            _loot = loot;
        }

        public void LateTick()
        {
            // Scaled time: the fixed step follows it, so views keep pace with a sped-up or paused simulation.
            float now = Time.time;
            _watched.Refresh();
            _map.Sync();
            _clock.Observe(now);
            _units.Sync(now);
            _loot.Sync();
        }
    }
}
