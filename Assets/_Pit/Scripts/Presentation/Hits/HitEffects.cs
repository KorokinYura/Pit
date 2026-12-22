using System;
using System.Collections.Generic;
using Pit.ContentAssets;
using Pit.Presentation.Map;
using Pit.Presentation.Units;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Profiling;
using UnityEngine;

namespace Pit.Presentation.Hits
{
    /// <summary>
    /// The drawn effects of the tick's hits and heals (<see cref="CombatEvents"/>), clips of
    /// <see cref="PresentationConfig.HitEffects"/> that play once where they started, on scaled time. A hit: a star and
    /// blood on the one who is hit, <see cref="PresentationConfig.HitHeightShare"/> up its body, and dust at its feet, all
    /// away from the attacker; with them the attacker's trail (<see cref="UnitView.Trail"/>) at its own feet, as it faces,
    /// one for all it hit in the tick. A crit has its own star and blood, and one crit makes the whole trail a crit's. A
    /// hit of a damage over time: only its effect's clip (<see cref="EffectAsset.TickClip"/>) at the feet. A heal that
    /// isn't regeneration: its light at the feet. A target that isn't drawn has them where the event says, on a body of the
    /// fallback look's height.
    /// All are on the overlay layer below the health bars: the debris (blood, dust, damage over time) undermost, over it the
    /// trails and heals, over them the stars, so a trail never hides where the blow lands. A clip that isn't filled in is
    /// not shown. New debris stops at <see cref="PresentationConfig.HitDebrisMax"/> effects on screen, everything at
    /// <see cref="PresentationConfig.HitEffectMax"/>. The objects are pooled; a change of the watched location releases all.
    /// </summary>
    public sealed class HitEffects : IDisposable
    {
        // Orders above PresentationConfig.HitEffectOrder, the debris'.
        private const int LightStep = 1;
        private const int StarStep = 2;

        private readonly CombatEvents _events;
        private readonly WatchedLocation _watched;
        private readonly UnitViews _units;
        private readonly UnitLooks _looks;
        private readonly ContentAssetIndex _assets;
        private readonly IsoProjection _projection;
        private readonly PresentationScene _scene;
        private readonly PresentationConfig _config;
        private readonly ClipPlayer _player = default;
        private readonly FacingRules _facing = default;
        private readonly ViewPool<HitEffectView> _pool;
        private readonly List<HitEffectView> _active = new List<HitEffectView>();
        // This tick's attackers, and whether a hit of theirs is a crit.
        private readonly Dictionary<Entity, bool> _swings = new Dictionary<Entity, bool>();
        private readonly ProfilerMarker _syncMarker = new ProfilerMarker("Pit.HitEffects.Sync");
        // Which blood clip the last hit showed.
        private int _bloodTurn;

        public HitEffects(CombatEvents events, WatchedLocation watched, UnitViews units, UnitLooks looks, ContentAssetIndex assets, IsoProjection projection, PresentationScene scene, PresentationConfig config, ViewDestroyer destroyer)
        {
            _events = events;
            _watched = watched;
            _units = units;
            _looks = looks;
            _assets = assets;
            _projection = projection;
            _scene = scene;
            _config = config;
            _pool = new ViewPool<HitEffectView>(Create, destroyer);
        }

        /// <summary>The effects on screen now (for tests).</summary>
        public int ActiveCount => _active.Count;

        /// <summary>Call after <see cref="CombatEvents.Sync"/> and <see cref="UnitViews.Sync"/> of the same frame, on scaled time.</summary>
        public void Sync(float now)
        {
            using var marker = _syncMarker.Auto();
            if (_watched.Changed)
            {
                ReleaseAll();
            }

            // First, so an effect that is over takes no place of a new one.
            Animate(now);
            // The debris last: in a crowded tick the trails and stars take the places left.
            ShowTrails(now);
            ShowStars(now);
            ShowHeals(now);
            ShowDebris(now);
        }

        /// <summary>Destroys every effect's object; the container calls it when the scope goes.</summary>
        public void Dispose()
        {
            _active.Clear();
            _pool.Dispose();
        }

        private void ShowTrails(float now)
        {
            var hits = _events.Hits;
            for (int i = 0; i < hits.Count; i++)
            {
                var hit = hits[i];
                if (!hit.IsOverTime)
                {
                    _swings.TryGetValue(hit.Source, out bool isCritical);
                    _swings[hit.Source] = isCritical || hit.IsCritical;
                }
            }

            foreach (var (attacker, isCritical) in _swings)
            {
                if (_units.TryGetDrawn(attacker, out var view) && TrailOf(view.Trail, isCritical) is { } clip)
                {
                    ShowLight(clip, view.Position, _facing.IsMirrored(view.Facing), LightStep, now);
                }
            }

            _swings.Clear();
        }

        private SpriteClip? TrailOf(SwingTrail trail, bool isCritical)
        {
            var clips = _config.HitEffects;
            return trail switch
            {
                SwingTrail.Blade => isCritical ? clips.TrailCrit : clips.Trail,
                SwingTrail.Wide => isCritical ? clips.TrailWideCrit : clips.TrailWide,
                _ => null,
            };
        }

        private void ShowStars(float now)
        {
            var hits = _events.Hits;
            for (int i = 0; i < hits.Count; i++)
            {
                var hit = hits[i];
                if (!hit.IsOverTime)
                {
                    var feet = FeetOf(hit.Target, hit.Position, out var look);
                    var clip = hit.IsCritical ? _config.HitEffects.ImpactCrit : _config.HitEffects.Impact;
                    ShowLight(clip, StruckPoint(feet, look), IsBlownLeft(hit.Source, feet), StarStep, now);
                }
            }
        }

        private void ShowHeals(float now)
        {
            var heals = _events.Heals;
            for (int i = 0; i < heals.Count; i++)
            {
                var heal = heals[i];
                if (!heal.IsRegeneration)
                {
                    ShowLight(_config.HitEffects.Heal, FeetOf(heal.Target, heal.Position, out _), false, LightStep, now);
                }
            }
        }

        private void ShowDebris(float now)
        {
            var hits = _events.Hits;
            for (int i = 0; i < hits.Count; i++)
            {
                var hit = hits[i];
                var feet = FeetOf(hit.Target, hit.Position, out var look);
                if (hit.IsOverTime)
                {
                    if (_assets.TickClip(hit.EffectId) is { } clip)
                    {
                        ShowDebris(clip, feet, false, now);
                    }

                    continue;
                }

                bool isMirrored = IsBlownLeft(hit.Source, feet);
                ShowDebris(hit.IsCritical ? _config.HitEffects.BloodCrit : NextBlood(), StruckPoint(feet, look), isMirrored, now);
                ShowDebris(_config.HitEffects.Dust, feet, isMirrored, now);
            }
        }

        /// <summary>The blood clips in turns; null without any.</summary>
        private SpriteClip? NextBlood()
        {
            var clips = _config.HitEffects.Blood;
            if (clips.Length == 0)
            {
                return null;
            }

            _bloodTurn = (_bloodTurn + 1) % clips.Length;
            return clips[_bloodTurn];
        }

        /// <summary>Where the unit's feet are drawn, in the view root's space, and the look it is drawn with.</summary>
        /// <param name="position">World position of the unit at the event, used when it isn't drawn.</param>
        private Vector3 FeetOf(Entity unit, float2 position, out BodyLook look)
        {
            if (_units.TryGetDrawn(unit, out var view))
            {
                look = view.Look!;
                return view.Position;
            }

            look = _looks.Fallback;
            return _projection.ToView(position - _watched.Origin);
        }

        private Vector3 StruckPoint(Vector3 feet, BodyLook look)
        {
            return feet + new Vector3(0f, _looks.PickBoundsOf(look).yMax * _config.HitHeightShare, 0f);
        }

        /// <summary>Whether the attacker is drawn to the right of the one it hit; straight above or below it is neither side.</summary>
        private bool IsBlownLeft(Entity attacker, Vector3 feet)
        {
            return _units.TryGetDrawn(attacker, out var view) && view.Position.x > feet.x && !Mathf.Approximately(view.Position.x, feet.x);
        }

        /// <param name="step">How far above the debris it is drawn.</param>
        private void ShowLight(SpriteClip clip, Vector3 place, bool isMirrored, int step, float now)
        {
            Show(clip, place, isMirrored, _config.HitEffectOrder + step, _config.HitEffectMax, now);
        }

        private void ShowDebris(SpriteClip? clip, Vector3 place, bool isMirrored, float now)
        {
            Show(clip, place, isMirrored, _config.HitEffectOrder, Mathf.Min(_config.HitDebrisMax, _config.HitEffectMax), now);
        }

        /// <summary>Starts a clip, unless it isn't filled in or as many effects as <paramref name="limit"/> are on screen.</summary>
        private void Show(SpriteClip? clip, Vector3 place, bool isMirrored, int order, int limit, float now)
        {
            if (_active.Count >= limit || clip == null || !clip.IsComplete)
            {
                return;
            }

            var view = _pool.Get();
            view.Clip = clip;
            view.StartTime = now;
            view.Frame = 0;
            view.Root.transform.localPosition = place;
            view.Renderer.sprite = clip.Frames[0];
            if (view.Renderer.flipX != isMirrored)
            {
                view.Renderer.flipX = isMirrored;
            }

            if (view.Renderer.sortingOrder != order)
            {
                view.Renderer.sortingOrder = order;
            }

            _active.Add(view);
        }

        /// <summary>Shows each effect's frame of now and releases the ones that are over.</summary>
        private void Animate(float now)
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var view = _active[i];
                var clip = view.Clip!;
                int frame = _player.PassingFrame(clip.Frames.Length, clip.FramesPerSecond, now - view.StartTime);
                if (frame < 0)
                {
                    ReleaseAt(i);
                }
                else if (frame != view.Frame)
                {
                    view.Renderer.sprite = clip.Frames[frame];
                    view.Frame = frame;
                }
            }
        }

        /// <summary>Releases the active effect at <paramref name="index"/>; the last one takes its place (order doesn't matter).</summary>
        private void ReleaseAt(int index)
        {
            _pool.Release(_active[index]);
            int last = _active.Count - 1;
            _active[index] = _active[last];
            _active.RemoveAt(last);
        }

        private void ReleaseAll()
        {
            foreach (var view in _active)
            {
                _pool.Release(view);
            }

            _active.Clear();
        }

        private HitEffectView Create()
        {
            var root = new GameObject("HitEffect");
            root.transform.SetParent(_scene.ViewRoot, false);
            var renderer = root.AddComponent<SpriteRenderer>();
            renderer.sortingLayerName = _config.OverlayLayer;
            return new HitEffectView(root, renderer);
        }
    }
}
