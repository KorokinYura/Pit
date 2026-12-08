using Pit.Presentation.Follow;
using Pit.Presentation.Hits;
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
        private readonly PropFade _fade;
        private readonly HitNumbers _numbers;
        private readonly LootViews _loot;
        private readonly Selection _selection;
        private readonly CameraRig _camera;

        public PresentationLoop(WatchedLocation watched, MapView map, TickClock clock, UnitViews units, PropFade fade, HitNumbers numbers, LootViews loot, Selection selection, CameraRig camera)
        {
            _watched = watched;
            _map = map;
            _clock = clock;
            _units = units;
            _fade = fade;
            _numbers = numbers;
            _loot = loot;
            _selection = selection;
            _camera = camera;
        }

        public void LateTick()
        {
            // Scaled time: the fixed step follows it, so views keep pace with a sped-up or paused simulation.
            float now = Time.time;
            _watched.Refresh();
            _map.Sync();
            _clock.Observe(now);
            _units.Sync(now);
            // Unscaled: a fade is a view effect, so it finishes while the game is paused or sped up.
            _fade.Sync(Time.unscaledDeltaTime);
            _numbers.Sync(now);
            _loot.Sync();
            _selection.Sync();
            _camera.Sync();
        }
    }
}
