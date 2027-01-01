using Pit.Presentation.Follow;
using Pit.Presentation.Hits;
using Pit.Presentation.Input;
using Pit.Presentation.Loot;
using Pit.Presentation.Map;
using Pit.Presentation.Projectiles;
using Pit.Presentation.Roster;
using Pit.Presentation.Settings;
using Pit.Presentation.Spells;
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
        private readonly SwitchFade _switchFade;
        private readonly MapView _map;
        private readonly BuildingHover _hover;
        private readonly TickClock _clock;
        private readonly CombatEvents _events;
        private readonly Rejections _rejections;
        private readonly FieldDetails _details;
        private readonly UnitViews _units;
        private readonly NpcViews _npcs;
        private readonly PassageMarks _passages;
        private readonly ProjectileViews _projectiles;
        private readonly FallingSpells _spells;
        private readonly BlockMoves _blocks;
        private readonly HitReactions _reactions;
        private readonly HitEffects _effects;
        private readonly MoveTrails _trails;
        private readonly PropFade _fade;
        private readonly Wind _wind;
        private readonly HitNumbers _numbers;
        private readonly LootViews _loot;
        private readonly LootLabels _lootLabels;
        private readonly HealThresholdEdits _healEdits;
        private readonly ManaThresholdEdits _manaEdits;
        private readonly SearchRadiusEdits _radiusEdits;
        private readonly Selection _selection;
        private readonly Aiming _aiming;
        private readonly AimedUnitHighlight _unitHighlight;
        private readonly PathLines _paths;
        private readonly AimShape _aimShape;
        private readonly RosterReader _roster;
        private readonly NpcRemarks _remarks;
        private readonly HubWalkers _walkers;
        private readonly Standers _standers;
        private readonly WaterSteps _steps;
        private readonly CameraRig _camera;
        private readonly MeadowStrips _meadows;
        private readonly GrassPress _press;
        private readonly CameraShake _shake;

        public PresentationLoop(ScreenMode screen, WatchedLocation watched, SwitchFade switchFade, MapView map, BuildingHover hover, TickClock clock, CombatEvents events, Rejections rejections, FieldDetails details, UnitViews units, NpcViews npcs, PassageMarks passages, ProjectileViews projectiles, FallingSpells spells, BlockMoves blocks, HitReactions reactions, HitEffects effects, MoveTrails trails, PropFade fade, Wind wind, HitNumbers numbers, LootViews loot, LootLabels lootLabels, HealThresholdEdits healEdits, ManaThresholdEdits manaEdits, SearchRadiusEdits radiusEdits, Selection selection, Aiming aiming, AimedUnitHighlight unitHighlight, PathLines paths, AimShape aimShape, RosterReader roster, NpcRemarks remarks, HubWalkers walkers, Standers standers, WaterSteps steps, CameraRig camera, MeadowStrips meadows, GrassPress press, CameraShake shake)
        {
            _screen = screen;
            _watched = watched;
            _switchFade = switchFade;
            _map = map;
            _hover = hover;
            _clock = clock;
            _events = events;
            _rejections = rejections;
            _details = details;
            _units = units;
            _npcs = npcs;
            _passages = passages;
            _projectiles = projectiles;
            _spells = spells;
            _blocks = blocks;
            _reactions = reactions;
            _effects = effects;
            _trails = trails;
            _fade = fade;
            _wind = wind;
            _numbers = numbers;
            _loot = loot;
            _lootLabels = lootLabels;
            _healEdits = healEdits;
            _manaEdits = manaEdits;
            _radiusEdits = radiusEdits;
            _selection = selection;
            _aiming = aiming;
            _unitHighlight = unitHighlight;
            _paths = paths;
            _aimShape = aimShape;
            _roster = roster;
            _remarks = remarks;
            _walkers = walkers;
            _standers = standers;
            _steps = steps;
            _camera = camera;
            _meadows = meadows;
            _press = press;
            _shake = shake;
        }

        public void LateTick()
        {
            // Scaled time: the fixed step follows it, so views keep pace with a sped-up or paused simulation.
            float now = Time.time;
            // The window's mode first: a switch asked for shows after this frame.
            _screen.Sync();
            _watched.Refresh();
            // While the last place is still drawn: a switch keeps its picture. Unscaled: the fade is as long at any game speed.
            _switchFade.Sync(Time.unscaledDeltaTime);
            _map.Sync(_switchFade.HoldsMap);
            // The building under the pointer (sampled in Update) lit on the map just drawn.
            _hover.Sync();
            _clock.Observe(now);
            // The tick's hits, heals and mana restores, read once for all that shows them.
            _events.Sync();
            _rejections.Sync();
            // Whether Alt shows the field's details, before what draws them.
            _details.Sync();
            _units.Sync(now);
            // Before the grass gives way.
            _npcs.Sync(now);
            // Over the map and all that stands on it.
            _passages.Sync();
            // In the order it reads: what is in the field, then the signs of a hit; nothing visible depends on it.
            _projectiles.Sync(now);
            _spells.Sync(now);
            // On the unit views just drawn, over their standing clip, and before the sparks, which fly from the lifted shield.
            _blocks.Sync(now);
            // On the unit views just drawn, this tick's corpses and bodies too; scaled time, so they stand still in a paused game.
            _reactions.Sync(now);
            // Where those views stand; under the numbers, on the same time.
            _effects.Sync(now);
            // After the effects, which play them and first take away what is over.
            _trails.Sync(now);
            // Unscaled: a fade is a view effect, so it finishes while the game is paused or sped up.
            _fade.Sync(Time.unscaledDeltaTime);
            // Unscaled too: the wind blows on in a paused game.
            _wind.Sync(Time.unscaledDeltaTime);
            _numbers.Sync(now);
            _loot.Sync();
            _lootLabels.Sync();
            // What the sliders asked for this frame.
            _healEdits.Send(_clock.Tick);
            _manaEdits.Send(_clock.Tick);
            _radiusEdits.Send(_clock.Tick);
            _selection.Sync();
            // Off once its character isn't the selected one, before it is drawn and before the bottom bar reads its keys.
            _aiming.Sync();
            // By the aiming just checked, and after the unit views: the outline copies the frames they just got.
            _unitHighlight.Sync();
            // After the unit views (their drawn feet) and the selection (whose line stands out).
            _paths.Sync();
            // Under the cursor by the camera's last place: Cinemachine moves the camera only after this loop, in LateUpdate.
            _aimShape.Sync();
            // What the UI's windows show, read once for all of them.
            _roster.Read();
            // By the fights just read, over the NPCs drawn above. Unscaled: a remark is as long to read at any game speed.
            _remarks.Sync(Time.unscaledTime);
            // The hub view's walkers, from the roster just read.
            _walkers.Sync(now);
            // Who is on its feet, now that all are in their places: read once, for the water here and the grass below.
            _standers.Sync();
            // On the map drawn above; scaled, so in a paused game nothing splashes.
            _steps.Sync(now);
            _camera.Sync();
            // After the camera's target is in its place: on a new map the camera jumps there in this frame, and the grass is there with it.
            _meadows.Sync(_clock.IsNewTick);
            // On the grass just built, under all that is drawn by now, bodies and walkers too, and where the target says the camera
            // will be. Unscaled: trodden grass rises in a paused game.
            _press.Sync(Time.unscaledDeltaTime);
            // The tick's crits on the drawn picture, over the camera's own place; real time, so it ends in a paused game.
            _shake.Sync(Time.unscaledTime);
        }
    }
}
