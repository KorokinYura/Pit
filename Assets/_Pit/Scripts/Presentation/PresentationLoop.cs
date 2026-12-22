using Pit.Presentation.Follow;
using Pit.Presentation.Hits;
using Pit.Presentation.Input;
using Pit.Presentation.Loot;
using Pit.Presentation.Map;
using Pit.Presentation.Projectiles;
using Pit.Presentation.Roster;
using Pit.Presentation.Settings;
using Pit.Presentation.Units;
using Pit.Presentation.Village;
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
        private readonly ScreenMode _screen;
        private readonly WatchedLocation _watched;
        private readonly MapView _map;
        private readonly BuildingHover _hover;
        private readonly TickClock _clock;
        private readonly Rejections _rejections;
        private readonly FieldDetails _details;
        private readonly UnitViews _units;
        private readonly PropFade _fade;
        private readonly ProjectileViews _projectiles;
        private readonly HitNumbers _numbers;
        private readonly LootViews _loot;
        private readonly LootLabels _lootLabels;
        private readonly HealThresholdEdits _healEdits;
        private readonly ManaThresholdEdits _manaEdits;
        private readonly SearchRadiusEdits _radiusEdits;
        private readonly Selection _selection;
        private readonly PathLines _paths;
        private readonly RosterReader _roster;
        private readonly HubWalkers _walkers;
        private readonly CameraRig _camera;

        public PresentationLoop(ScreenMode screen, WatchedLocation watched, MapView map, BuildingHover hover, TickClock clock, Rejections rejections, FieldDetails details, UnitViews units, PropFade fade, ProjectileViews projectiles, HitNumbers numbers, LootViews loot, LootLabels lootLabels, HealThresholdEdits healEdits, ManaThresholdEdits manaEdits, SearchRadiusEdits radiusEdits, Selection selection, PathLines paths, RosterReader roster, HubWalkers walkers, CameraRig camera)
        {
            _screen = screen;
            _watched = watched;
            _map = map;
            _hover = hover;
            _clock = clock;
            _rejections = rejections;
            _details = details;
            _units = units;
            _fade = fade;
            _projectiles = projectiles;
            _numbers = numbers;
            _loot = loot;
            _lootLabels = lootLabels;
            _healEdits = healEdits;
            _manaEdits = manaEdits;
            _radiusEdits = radiusEdits;
            _selection = selection;
            _paths = paths;
            _roster = roster;
            _walkers = walkers;
            _camera = camera;
        }

        public void LateTick()
        {
            // Scaled time: the fixed step follows it, so views keep pace with a sped-up or paused simulation.
            float now = Time.time;
            // The window's mode first: a switch asked for shows after this frame.
            _screen.Sync();
            _watched.Refresh();
            _map.Sync();
            // The building under the pointer (sampled in Update) lit on the map just drawn.
            _hover.Sync();
            _clock.Observe(now);
            _rejections.Sync();
            // Whether Alt shows the field's details, before what draws them; real time: a tap is as long at any game speed.
            _details.Sync(Time.unscaledTime);
            _units.Sync(now);
            // Unscaled: a fade is a view effect, so it finishes while the game is paused or sped up.
            _fade.Sync(Time.unscaledDeltaTime);
            // Before the numbers: the frame that shows a shot's number no longer shows its arrow.
            _projectiles.Sync(now);
            _numbers.Sync(now);
            _loot.Sync();
            _lootLabels.Sync();
            // What the sliders asked for this frame.
            _healEdits.Send(_clock.Tick);
            _manaEdits.Send(_clock.Tick);
            _radiusEdits.Send(_clock.Tick);
            _selection.Sync();
            // After the unit views (their drawn feet) and the selection (whose line stands out).
            _paths.Sync();
            // What the UI's windows show, read once for all of them.
            _roster.Read();
            // The hub view's walkers, from the roster just read.
            _walkers.Sync(now);
            _camera.Sync();
        }
    }
}
