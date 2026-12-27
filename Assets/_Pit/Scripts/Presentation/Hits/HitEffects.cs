using System;
using System.Collections.Generic;
using Pit.ContentAssets;
using Pit.Presentation.Map;
using Pit.Presentation.Units;
using Pit.Sim.Combat;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Profiling;
using UnityEngine;

namespace Pit.Presentation.Hits
{
    /// <summary>
    /// The drawn effects of the tick's hits, areas, heals and rises (<see cref="CombatEvents"/>), clips of
    /// <see cref="PresentationConfig.HitEffects"/> and of the content that play once where they started, on scaled time. A
    /// hit: a star and blood on the one who is hit, <see cref="PresentationConfig.HitHeightShare"/> up its body, and dust at
    /// its feet, all the way the hit drives them (<see cref="HitWays"/>); with a blow's the attacker's trail
    /// (<see cref="UnitView.Trail"/>) at its own feet, as it faces, one for all it hit in the tick, but none for a
    /// projectile's hit, which no swing landed, nor for a hit of one drawn as it casts or shouts. An area that landed, also one
    /// that hurt nobody: its skill's clip in its middle on the ground, a round one (<see cref="SkillAsset.AreaClip"/>) or a
    /// cone's for the way it points on the screen (<see cref="SkillAsset.ConeClips"/>); it is the trail of the swing that
    /// landed it, so that attacker has no other. A crit has its own star and blood, and one crit makes the whole trail a
    /// crit's. A hit of a damage over time: only its effect's clip (<see cref="EffectAsset.TickClip"/>) at the feet. A heal that
    /// isn't regeneration: its light at the feet of the living unit; one that fell in the same tick has none. One who is hit and
    /// isn't drawn has the hit's where the event says, on a body of the fallback look's height. A dead member that starts to get
    /// up: a light where its body lies.
    /// All but an area that lies on the ground are on the overlay layer below the health bars: the debris (blood, dust, damage
    /// over time) undermost, over it the trails, areas, heals and rises, over them the stars, so a trail never hides where the
    /// blow lands. An area whose skill says so (<see cref="SkillAsset.IsAreaOnGround"/>) is on the ground layer at
    /// <see cref="PresentationConfig.AimOrder"/>, under loot, shadows, units and bodies, and drawn with
    /// <see cref="PresentationConfig.GroundAreaMaterial"/>, so no tall grass covers its edge; so is what <see cref="MoveTrails"/>
    /// leaves on the ground (<see cref="LeaveOnGround"/>), which counts as debris. A clip that isn't filled in, checked
    /// once at the start, is not shown. New debris stops at <see cref="PresentationConfig.HitDebrisMax"/> effects in the
    /// watched location, on the screen or not, everything at <see cref="PresentationConfig.HitEffectMax"/>.
    /// The objects are pooled; a change of the watched location releases all.
    /// </summary>
    public sealed class HitEffects : IDisposable
    {
        // Orders above PresentationConfig.HitEffectOrder, the debris'.
        private const int LightStep = 1;
        private const int StarStep = 2;
        // A way this near the vertical is neither side: straight above or below, but for rounding.
        private const float SideThreshold = 1e-4f;

        private readonly CombatEvents _events;
        private readonly WatchedLocation _watched;
        private readonly UnitViews _units;
        private readonly HitWays _ways;
        private readonly UnitLooks _looks;
        private readonly ContentAssetIndex _assets;
        private readonly IsoProjection _projection;
        private readonly WaterSurface _waters;
        private readonly PresentationScene _scene;
        private readonly PresentationConfig _config;
        private readonly ClipPlayer _player = default;
        private readonly FacingRules _facing = default;
        private readonly ScreenWays _screenWays = default;
        private readonly ViewPool<HitEffectView> _pool;
        private readonly List<HitEffectView> _active = new List<HitEffectView>();
        // This tick's attackers, and whether a hit of theirs is a crit.
        private readonly Dictionary<Entity, bool> _swings = new Dictionary<Entity, bool>();
        // Of them, those whose swing landed an area that is drawn.
        private readonly HashSet<Entity> _areaAttackers = new HashSet<Entity>();
        private readonly ProfilerMarker _syncMarker = new ProfilerMarker("Pit.HitEffects.Sync");
        // The config's clips; null (or left out of the blood) when one isn't filled in.
        private readonly SpriteClip? _trail;
        private readonly SpriteClip? _trailCrit;
        private readonly SpriteClip? _trailWide;
        private readonly SpriteClip? _trailWideCrit;
        private readonly SpriteClip? _impact;
        private readonly SpriteClip? _impactCrit;
        private readonly SpriteClip? _bloodCrit;
        private readonly SpriteClip? _dust;
        private readonly SpriteClip? _heal;
        private readonly SpriteClip? _rise;
        private readonly SpriteClip[] _blood;
        // The config's sorting layers by id: a renderer's layer name is a new string at every read.
        private readonly int _overlayLayer;
        private readonly int _groundLayer;
        // Which blood clip the last hit showed.
        private int _bloodTurn;

        public HitEffects(CombatEvents events, WatchedLocation watched, UnitViews units, HitWays ways, UnitLooks looks, ContentAssetIndex assets, IsoProjection projection, WaterSurface waters, PresentationScene scene, PresentationConfig config, ViewDestroyer destroyer)
        {
            _events = events;
            _watched = watched;
            _units = units;
            _ways = ways;
            _looks = looks;
            _assets = assets;
            _projection = projection;
            _waters = waters;
            _scene = scene;
            _config = config;
            _pool = new ViewPool<HitEffectView>(Create, destroyer);
            var clips = config.HitEffects;
            _trail = Filled(clips.Trail);
            _trailCrit = Filled(clips.TrailCrit);
            _trailWide = Filled(clips.TrailWide);
            _trailWideCrit = Filled(clips.TrailWideCrit);
            _impact = Filled(clips.Impact);
            _impactCrit = Filled(clips.ImpactCrit);
            _bloodCrit = Filled(clips.BloodCrit);
            _dust = Filled(clips.Dust);
            _heal = Filled(clips.Heal);
            _rise = Filled(clips.Rise);
            _blood = Array.FindAll(clips.Blood, blood => blood.IsComplete);
            _overlayLayer = SortingLayer.NameToID(config.OverlayLayer);
            _groundLayer = SortingLayer.NameToID(config.GroundLayer);
        }

        /// <summary>The effects drawn now in the watched location, on the screen or not (for tests).</summary>
        public int ActiveCount => _active.Count;

        /// <summary>Makes <see cref="PresentationConfig.HitEffectPrewarm"/> hidden effects, so the first hits make none (<see cref="HitPrewarm"/>).</summary>
        public void Prewarm()
        {
            _pool.Prewarm(_config.HitEffectPrewarm);
        }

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
            // The debris last: in a crowded tick the areas, trails and stars take the places left.
            ShowAreas(now);
            ShowTrails(now);
            ShowStars(now);
            ShowHeals(now);
            ShowRises(now);
            ShowDebris(now);
        }

        /// <summary>
        /// Starts a clip that plays once at a place on the ground, unless there is none or the debris' limit is reached. Call
        /// after <see cref="Sync"/> of the same frame, which first takes away what is over.
        /// </summary>
        /// <param name="place">In the view root's space.</param>
        public void LeaveOnGround(SpriteClip? clip, Vector3 place, bool isMirrored, float now)
        {
            Show(clip, place, isMirrored, _groundLayer, _config.AimOrder, DebrisLimit(), now);
        }

        /// <summary>Destroys every effect's object; the container calls it when the scope goes.</summary>
        public void Dispose()
        {
            _active.Clear();
            _pool.Dispose();
        }

        private void ShowAreas(float now)
        {
            var areas = _events.Areas;
            for (int i = 0; i < areas.Count; i++)
            {
                var area = areas[i];
                bool isMirrored = false;
                var clip = math.any(area.Direction != float2.zero) ? ConeClipOf(area, out isMirrored) : _assets.AreaClip(area.SkillId);
                if (clip == null)
                {
                    continue;
                }

                var place = _projection.ToView(area.Position - _watched.Origin);
                if (_assets.IsAreaOnGround(area.SkillId))
                {
                    Show(clip, place, isMirrored, _groundLayer, _config.AimOrder, _config.HitEffectMax, now);
                }
                else
                {
                    ShowLight(clip, place, isMirrored, LightStep, now);
                }

                // A shot bursts far from its shooter, who may land a blow in the same tick.
                if (!area.IsShot)
                {
                    _areaAttackers.Add(area.Source);
                }
            }
        }

        /// <summary>
        /// The clip drawn for the way nearest to the cone's on the screen: the projection turns it away from the one on the
        /// ground.
        /// </summary>
        private SpriteClip? ConeClipOf(in AreaHitEvent area, out bool isMirrored)
        {
            int way = _screenWays.Nearest(_projection.Axes().ToView(area.Direction), out isMirrored);
            return _assets.ConeClip(area.SkillId, way);
        }

        private void ShowTrails(float now)
        {
            var hits = _events.Hits;
            for (int i = 0; i < hits.Count; i++)
            {
                var hit = hits[i];
                if (!hit.IsOverTime && !hit.IsShot && !_areaAttackers.Contains(hit.Source))
                {
                    _swings.TryGetValue(hit.Source, out bool isCritical);
                    _swings[hit.Source] = isCritical || hit.IsCritical;
                }
            }

            foreach (var (attacker, isCritical) in _swings)
            {
                // Drawn as a cast or a shout, no weapon is swung; a bow has no trail of its own.
                if (_units.TryGetDrawn(attacker, out var view) && SwingsWeapon(view) && TrailOf(view.Trail, isCritical) is { } clip)
                {
                    ShowLight(clip, view.Position, _facing.IsMirrored(view.Facing), LightStep, now);
                }
            }

            _swings.Clear();
            _areaAttackers.Clear();
        }

        private bool SwingsWeapon(UnitView view) => view.Clip != UnitClip.Swing || view.Motion is not (SwingMotion.Cast or SwingMotion.Shout);

        private SpriteClip? TrailOf(SwingTrail trail, bool isCritical)
        {
            return trail switch
            {
                SwingTrail.Blade => isCritical ? _trailCrit : _trail,
                SwingTrail.Wide => isCritical ? _trailWideCrit : _trailWide,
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
                    ShowLight(hit.IsCritical ? _impactCrit : _impact, StruckPoint(feet, look), IsBlownLeft(hit, feet), StarStep, now);
                }
            }
        }

        private void ShowHeals(float now)
        {
            var heals = _events.Heals;
            for (int i = 0; i < heals.Count; i++)
            {
                var heal = heals[i];
                // Only the living, as their flash: one healed and then killed in the same tick just falls.
                if (!heal.IsRegeneration && _units.TryGetView(heal.Target, out var view))
                {
                    ShowLight(_heal, view.Position, false, LightStep, now);
                }
            }
        }

        private void ShowRises(float now)
        {
            var rises = _events.Rises;
            for (int i = 0; i < rises.Count; i++)
            {
                ShowLight(_rise, _projection.ToView(rises[i].Position - _watched.Origin), false, LightStep, now);
            }
        }

        private void ShowDebris(float now)
        {
            var axes = _projection.Axes();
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

                bool isMirrored = IsBlownLeft(hit, feet);
                ShowDebris(hit.IsCritical ? _bloodCrit : NextBlood(), StruckPoint(feet, look), isMirrored, now);
                // Water doesn't dust: who moves there splashes (WaterSteps).
                if (!_waters.TryGetShallow(axes.ToLocal(feet), out _))
                {
                    ShowDebris(_dust, feet, isMirrored, now);
                }
            }
        }

        /// <summary>The blood clips in turns; null without any.</summary>
        private SpriteClip? NextBlood()
        {
            if (_blood.Length == 0)
            {
                return null;
            }

            _bloodTurn = (_bloodTurn + 1) % _blood.Length;
            return _blood[_bloodTurn];
        }

        /// <summary>Where the unit's feet are drawn, in the view root's space, and the look it is drawn with.</summary>
        /// <param name="position">World position of the unit at the hit, used when it isn't drawn.</param>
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

        /// <summary>Whether the hit drives to the left of the screen; straight up or down is neither side.</summary>
        private bool IsBlownLeft(in HitEvent hit, Vector3 feet)
        {
            return _ways.Of(hit, feet).x < -SideThreshold;
        }

        /// <param name="step">How far above the debris it is drawn.</param>
        private void ShowLight(SpriteClip? clip, Vector3 place, bool isMirrored, int step, float now)
        {
            Show(clip, place, isMirrored, _overlayLayer, _config.HitEffectOrder + step, _config.HitEffectMax, now);
        }

        private void ShowDebris(SpriteClip? clip, Vector3 place, bool isMirrored, float now)
        {
            Show(clip, place, isMirrored, _overlayLayer, _config.HitEffectOrder, DebrisLimit(), now);
        }

        private int DebrisLimit() => Mathf.Min(_config.HitDebrisMax, _config.HitEffectMax);

        /// <summary>Starts a clip, unless there is none or as many effects as <paramref name="limit"/> are drawn.</summary>
        private void Show(SpriteClip? clip, Vector3 place, bool isMirrored, int layer, int order, int limit, float now)
        {
            if (_active.Count >= limit || clip == null)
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

            // The view may have shown an effect of the other layer before.
            if (view.Renderer.sortingLayerID != layer)
            {
                view.Renderer.sortingLayerID = layer;
            }

            if (view.Renderer.sortingOrder != order)
            {
                view.Renderer.sortingOrder = order;
            }

            var material = layer == _groundLayer ? _config.GroundAreaMaterial : view.OwnMaterial;
            if (view.Renderer.sharedMaterial != material)
            {
                view.Renderer.sharedMaterial = material;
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

        private SpriteClip? Filled(SpriteClip clip)
        {
            return clip.IsComplete ? clip : null;
        }

        private HitEffectView Create()
        {
            var root = new GameObject("HitEffect");
            root.transform.SetParent(_scene.ViewRoot, false);
            var renderer = root.AddComponent<SpriteRenderer>();
            renderer.sortingLayerID = _overlayLayer;
            return new HitEffectView(root, renderer);
        }
    }
}
