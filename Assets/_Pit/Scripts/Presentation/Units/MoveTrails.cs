using System;
using System.Collections.Generic;
using Pit.ContentAssets;
using Pit.Presentation.Hits;
using Pit.Presentation.Map;
using Pit.Sim.Combat;
using Pit.Sim.Locations;
using Pit.Sim.Movement;
using Unity.Collections;
using Unity.Entities;
using Unity.Profiling;
using UnityEngine;

namespace Pit.Presentation.Units
{
    /// <summary>
    /// What the watched location's units leave on the ground at each step they don't walk: streaks of light behind a charge
    /// (<see cref="HitEffectClips.ChargeStreaks"/>, by the step's way on the screen) and dust under a unit that is knocked back
    /// (<see cref="HitEffectClips.PushDust"/>). <see cref="HitEffects"/> plays them, once each where they were left.
    /// The state of a tick moves its unit in the next one, so a tick's frame asks who had it in the tick before: every step of a
    /// run or a push counts, its last one too, and none before it. A view is drawn a tick behind: the dust is left as the step
    /// starts, at the drawn feet, and the streaks, which reach back over the step, a tick later, as the drawn runner has made
    /// it. A move or follow order takes the runner over before the tick's step, which then has none. A step too short to walk
    /// (<see cref="PresentationConfig.MoveThreshold"/>), as of a unit held by a wall or something low, leaves none; nor does one in the
    /// shallows, which splash instead (<see cref="WaterSteps"/>).
    /// Reads the world only on a new tick, and only the units that charge or are pushed.
    /// </summary>
    public sealed class MoveTrails
    {
        private readonly EntityManager _entityManager;
        private readonly WatchedLocation _watched;
        private readonly TickClock _clock;
        private readonly UnitViews _units;
        private readonly IsoProjection _projection;
        private readonly HitEffects _effects;
        private readonly WaterSurface _waters;
        private readonly PresentationConfig _config;
        private readonly ScreenWays _ways = default;
        private readonly EntityQuery _chargingQuery;
        private readonly EntityQuery _pushedQuery;
        // Who charged and who was pushed in the newest tick read.
        private readonly List<Entity> _charging = new List<Entity>();
        private readonly List<Entity> _pushed = new List<Entity>();
        // The streaks of the steps being drawn now.
        private readonly List<Streak> _streaks = new List<Streak>();
        private readonly ProfilerMarker _syncMarker = new ProfilerMarker("Pit.MoveTrails.Sync");
        // The config's clips, checked once; null when one isn't filled in.
        private readonly SpriteClip?[] _streakClips;
        private readonly SpriteClip? _dust;
        // The location both queries are filtered by; -1 before the first.
        private int _filteredIndex = -1;

        public MoveTrails(World world, WatchedLocation watched, TickClock clock, UnitViews units, IsoProjection projection, HitEffects effects, WaterSurface waters, PresentationConfig config)
        {
            _entityManager = world.EntityManager;
            _watched = watched;
            _clock = clock;
            _units = units;
            _projection = projection;
            _effects = effects;
            _waters = waters;
            _config = config;
            _streakClips = Array.ConvertAll(config.HitEffects.ChargeStreaks, Filled);
            _dust = Filled(config.HitEffects.PushDust);
            // Owned by the world and disposed with it. Both states are enableable: only units that have them enabled match.
            _chargingQuery = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<Charge>(), ComponentType.ReadOnly<LocationId>());
            _pushedQuery = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<Push>(), ComponentType.ReadOnly<LocationId>());
        }

        /// <summary>Call after <see cref="UnitViews.Sync"/> and <see cref="HitEffects.Sync"/> of the same frame, on scaled time.</summary>
        public void Sync(float now)
        {
            using var marker = _syncMarker.Auto();
            if (_watched.Changed)
            {
                // What was left on the ground goes with the effects.
                _charging.Clear();
                _pushed.Clear();
                _streaks.Clear();
            }

            if (!_watched.IsLocation || !_clock.IsNewTick)
            {
                return;
            }

            LeaveStreaks(now);
            if (_charging.Count > 0 || _pushed.Count > 0)
            {
                var axes = _projection.Axes();
                AddStreaks(axes);
                LeaveDust(axes, now);
            }

            ReadMovers();
        }

        private void LeaveStreaks(float now)
        {
            foreach (var streak in _streaks)
            {
                _effects.LeaveOnGround(streak.Clip, streak.Place, streak.IsMirrored, now);
            }

            _streaks.Clear();
        }

        /// <summary>The streaks of the steps the views start to make now, for the next tick.</summary>
        private void AddStreaks(in ViewAxes axes)
        {
            foreach (var unit in _charging)
            {
                // The streaks reach over the whole step.
                if (!TryGetStep(unit, axes, out var view, out var step) || IsOrderedOff(unit) || _waters.TryGetShallow(view.Previous, out _) || _waters.TryGetShallow(view.Current, out _))
                {
                    continue;
                }

                int way = _ways.Nearest(step, out bool isMirrored);
                if (way < _streakClips.Length)
                {
                    _streaks.Add(new Streak(_streakClips[way], axes.PlaceOf(view.Current), isMirrored));
                }
            }
        }

        /// <summary>
        /// Whether a move or follow order broke the unit's charge off, so that this tick's step is already its walk's: an order cancels it
        /// before the movement and the same tick ends it. A stun or a push cancels it after its step and it ends a tick later, an
        /// arrival ends it uncancelled; those steps are the run's.
        /// </summary>
        private bool IsOrderedOff(Entity unit)
        {
            return !_entityManager.IsComponentEnabled<Charge>(unit) && _entityManager.GetComponentData<Charge>(unit).IsCancelled;
        }

        private void LeaveDust(in ViewAxes axes, float now)
        {
            foreach (var unit in _pushed)
            {
                if (TryGetStep(unit, axes, out var view, out _) && !_waters.TryGetShallow(view.Previous, out _))
                {
                    _effects.LeaveOnGround(_dust, axes.PlaceOf(view.Previous), false, now);
                }
            }
        }

        /// <summary>The step a unit's view makes in this tick, on the screen; false for one that isn't drawn or stands.</summary>
        private bool TryGetStep(Entity unit, in ViewAxes axes, out UnitView view, out Vector2 step)
        {
            step = default;
            if (!_units.TryGetView(unit, out view!))
            {
                return false;
            }

            step = axes.ToView(view.Current - view.Previous);
            float least = _config.MoveThreshold * axes.ScreenTile;
            return step.sqrMagnitude >= least * least;
        }

        /// <summary>Who charges and who is pushed as of the newest tick, for the next one's step.</summary>
        private void ReadMovers()
        {
            _charging.Clear();
            _pushed.Clear();
            if (_filteredIndex != _watched.Index)
            {
                _filteredIndex = _watched.Index;
                var location = new LocationId { Index = _filteredIndex };
                _chargingQuery.SetSharedComponentFilter(location);
                _pushedQuery.SetSharedComponentFilter(location);
            }

            // Read-only access on the main thread after the simulation: finish any job still writing what is read.
            _chargingQuery.CompleteDependency();
            _pushedQuery.CompleteDependency();
            // Most ticks nobody does either: then nothing is copied.
            if (!_chargingQuery.IsEmpty)
            {
                using var units = _chargingQuery.ToEntityArray(Allocator.Temp);
                foreach (var unit in units)
                {
                    // One broken off runs no more.
                    if (!_entityManager.GetComponentData<Charge>(unit).IsCancelled)
                    {
                        _charging.Add(unit);
                    }
                }
            }

            if (!_pushedQuery.IsEmpty)
            {
                using var units = _pushedQuery.ToEntityArray(Allocator.Temp);
                foreach (var unit in units)
                {
                    _pushed.Add(unit);
                }
            }
        }

        private SpriteClip? Filled(SpriteClip clip)
        {
            return clip.IsComplete ? clip : null;
        }

        /// <summary>One charge's step: its clip and where, in the view root's space, the step ends.</summary>
        private readonly struct Streak
        {
            public readonly SpriteClip? Clip;
            public readonly Vector3 Place;
            public readonly bool IsMirrored;

            public Streak(SpriteClip? clip, Vector3 place, bool isMirrored)
            {
                Clip = clip;
                Place = place;
                IsMirrored = isMirrored;
            }
        }
    }
}
