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
    /// The drawn effects of the tick's hits, areas, heals, restored mana and rises (<see cref="CombatEvents"/>) and of the
    /// effects that landed in it (<see cref="UnitViews.Landings"/>), clips of
    /// <see cref="PresentationConfig.HitEffects"/> and of the content that play once where they started, on scaled time. A
    /// hit: a star and blood on the one who is hit, <see cref="PresentationConfig.HitHeightShare"/> up its body, and dust at
    /// its feet, all the way the hit drives them (<see cref="HitWays"/>); with a blow's the attacker's trail
    /// (<see cref="UnitView.Trail"/>) at its own feet, as it faces, one for all it hit in the tick, but none for a
    /// projectile's hit, which no swing landed, nor for a hit of one drawn as it casts or shouts; with any its skill's
    /// own clips, one where the star is (<see cref="SkillAsset.HitClip"/>) and one on the ground at the feet
    /// (<see cref="SkillAsset.StruckClip"/>; none in the shallows), drawn as an area is. An area that landed, also one
    /// that hurt nobody: its skill's clip in its middle on the ground, a round one (<see cref="SkillAsset.AreaClip"/>) or a
    /// cone's for the way it points on the screen (<see cref="SkillAsset.ConeClips"/>); it is the trail of the swing that
    /// landed it, so that attacker has no other. A crit has its own star and blood, and one crit makes the whole trail a
    /// crit's. Of a hit that a shield took a part of, crit or not, sparks fly from the drawn shield in place of the star and the
    /// blood. Of a parried hit there are only its own sparks, midway between the two drawn swords, and the attacker's trail. A
    /// hit of damage or healing over time: only its effect's clip (<see cref="EffectAsset.TickClip"/>) at the feet. A
    /// cast heal, mana from a skill or a potion, neither when it regenerated, and an effect that lands or starts anew
    /// (<see cref="EffectAsset.LandingClip"/>): a light at the feet, drawn as an area is, its circle on the ground under the unit,
    /// what climbs behind and before the body. Whom it helps is lit alive alone: one that fell in the
    /// same tick has none. One who is hit and isn't drawn has the hit's where the event says, on a body of the fallback look's
    /// height. A dead member that starts to get up: a light where its body lies.
    /// All but the areas, the struck ground and the lights on a unit are on the overlay layer below the health bars: the debris
    /// (blood, dust, damage and healing over time) undermost, over it the trails, skills' own hits and rises, over them the
    /// stars, so a trail never hides where the blow lands. An area's strips (<see cref="AreaClip.Strips"/>) stand among the units, each sorted at its own place as a
    /// unit is at its feet and drawn with the units' material; its ground part is on the ground layer at
    /// <see cref="PresentationConfig.AimOrder"/>, under loot, shadows, units and bodies, and drawn with
    /// <see cref="PresentationConfig.GroundAreaMaterial"/>, so no tall grass covers its edge; so is what <see cref="MoveTrails"/>
    /// leaves on the ground (<see cref="LeaveOnGround"/>), which counts as debris. A clip that isn't filled in, checked
    /// once at the start, is not shown. New debris stops at <see cref="PresentationConfig.HitDebrisMax"/> effects in the
    /// watched location, on the screen or not, everything at <see cref="PresentationConfig.HitEffectMax"/>, and of one tick the
    /// areas, the struck ground and the lights take the places left before the trails and the stars do; each of them is one
    /// effect, however many parts it has. The objects are pooled; a change of the watched location releases all.
    /// </summary>
    public sealed class HitEffects : IDisposable
    {
        // Orders above PresentationConfig.HitEffectOrder, the debris'.
        private const int UpperStep = 1;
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
        private readonly SortedSpriteMaterial _sortedMaterial;
        private readonly ClipPlayer _player = default;
        private readonly FacingRules _facing = default;
        private readonly ScreenWays _screenWays = default;
        private readonly ViewPool<HitEffectView> _pool;
        private readonly List<HitEffectView> _active = new List<HitEffectView>();
        // This tick's attackers, and whether a hit of theirs is a crit.
        private readonly Dictionary<Entity, bool> _swings = new Dictionary<Entity, bool>();
        // Of them, those whose swing landed an area that is drawn.
        private readonly HashSet<Entity> _areaAttackers = new HashSet<Entity>();
        // Whom the tick's heals, then its mana, have lit already: several who help one unit light it up once.
        private readonly HashSet<Entity> _lit = new HashSet<Entity>();
        private readonly ProfilerMarker _syncMarker = new ProfilerMarker("Pit.HitEffects.Sync");
        // The config's clips; null (or left out of the blood) when one isn't filled in.
        private readonly SpriteClip? _trail;
        private readonly SpriteClip? _trailCrit;
        private readonly SpriteClip? _trailWide;
        private readonly SpriteClip? _trailWideCrit;
        private readonly SpriteClip? _impact;
        private readonly SpriteClip? _impactCrit;
        private readonly SpriteClip? _blockSparks;
        private readonly SpriteClip? _parrySparks;
        private readonly SpriteClip? _bloodCrit;
        private readonly SpriteClip? _dust;
        private readonly AreaClip? _heal;
        private readonly AreaClip? _mana;
        private readonly SpriteClip? _rise;
        private readonly SpriteClip[] _blood;
        // The config's sorting layers by id: a renderer's layer name is a new string at every read.
        private readonly int _overlayLayer;
        private readonly int _groundLayer;
        private readonly int _unitLayer;
        // Fewer than the drawn objects: an area has one for each of its parts.
        private int _count;
        // Which blood clip the last hit showed.
        private int _bloodTurn;

        public HitEffects(CombatEvents events, WatchedLocation watched, UnitViews units, HitWays ways, UnitLooks looks, ContentAssetIndex assets, IsoProjection projection, WaterSurface waters, PresentationScene scene, PresentationConfig config, SortedSpriteMaterial sortedMaterial, ViewDestroyer destroyer)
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
            _sortedMaterial = sortedMaterial;
            _pool = new ViewPool<HitEffectView>(Create, destroyer);
            var clips = config.HitEffects;
            _trail = Filled(clips.Trail);
            _trailCrit = Filled(clips.TrailCrit);
            _trailWide = Filled(clips.TrailWide);
            _trailWideCrit = Filled(clips.TrailWideCrit);
            _impact = Filled(clips.Impact);
            _impactCrit = Filled(clips.ImpactCrit);
            _blockSparks = Filled(clips.BlockSparks);
            _parrySparks = Filled(clips.ParrySparks);
            _bloodCrit = Filled(clips.BloodCrit);
            _dust = Filled(clips.Dust);
            _heal = Filled(clips.Heal);
            _mana = Filled(clips.Mana);
            _rise = Filled(clips.Rise);
            _blood = Array.FindAll(clips.Blood, blood => blood.IsComplete);
            _overlayLayer = SortingLayer.NameToID(config.OverlayLayer);
            _groundLayer = SortingLayer.NameToID(config.GroundLayer);
            _unitLayer = SortingLayer.NameToID(config.UnitLayer);
        }

        /// <summary>The effects drawn now in the watched location, on the screen or not (for tests).</summary>
        public int ActiveCount => _count;

        /// <summary>Makes <see cref="PresentationConfig.HitEffectPrewarm"/> hidden objects, so the first hits make none (<see cref="HitPrewarm"/>).</summary>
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
            // In a crowded tick the first take the places left: what comes seldom and is looked for, then a blow's, the debris last.
            ShowAreas(now);
            ShowStruckGround(now);
            ShowHeals(now);
            ShowMana(now);
            ShowLandings(now);
            ShowRises(now);
            ShowTrails(now);
            ShowStars(now);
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
            _count = 0;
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
                ShowArea(clip, place, isMirrored, now);
                // A shot bursts far from its shooter, who may land a blow in the same tick.
                if (!area.IsShot)
                {
                    _areaAttackers.Add(area.Source);
                }
            }
        }

        /// <summary>What the tick's hits do to the ground under whom they strike: in the shallows there is none to crack.</summary>
        private void ShowStruckGround(float now)
        {
            var axes = _projection.Axes();
            var hits = _events.Hits;
            for (int i = 0; i < hits.Count; i++)
            {
                var hit = hits[i];
                if (!hit.IsOverTime && !hit.IsParried && _assets.StruckClip(hit.SkillId) is { } clip)
                {
                    var feet = FeetOf(hit.Target, hit.Position, out _);
                    if (!IsInShallows(feet, axes))
                    {
                        ShowArea(clip, feet, IsBlownLeft(hit, feet), now);
                    }
                }
            }
        }

        private void ShowArea(AreaClip clip, Vector3 place, bool isMirrored, float now)
        {
            if (_count >= _config.HitEffectMax)
            {
                return;
            }

            bool isCounted = true;
            if (clip.Ground.Length > 0)
            {
                Start(clip.Ground, clip.FramesPerSecond, place, isMirrored, _groundLayer, _config.AimOrder, isCounted, now);
                isCounted = false;
            }

            foreach (var strip in clip.Strips)
            {
                // The order of the units' own groups, so only the places decide.
                Start(strip.Frames, clip.FramesPerSecond, place + new Vector3(0f, strip.Place, 0f), isMirrored, _unitLayer, 0, isCounted, now);
                isCounted = false;
            }
        }

        /// <summary>
        /// The clip drawn for the way nearest to the cone's on the screen: the projection turns it away from the one on the
        /// ground.
        /// </summary>
        private AreaClip? ConeClipOf(in AreaHitEvent area, out bool isMirrored)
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
                    ShowOverUnits(clip, view.Position, _facing.IsMirrored(view.Facing), UpperStep, now);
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
                if (hit.IsOverTime)
                {
                    continue;
                }

                var feet = FeetOf(hit.Target, hit.Position, out var look);
                var struck = StruckPoint(feet, look);
                bool isMirrored = IsBlownLeft(hit, feet);
                if (hit.IsParried)
                {
                    ShowOverUnits(_parrySparks, SwordsPoint(hit.Target, struck), isMirrored, StarStep, now);
                    continue;
                }

                if (hit.IsBlocked)
                {
                    ShowOverUnits(_blockSparks, ShieldPoint(hit.Target, struck), isMirrored, StarStep, now);
                }
                else
                {
                    ShowOverUnits(hit.IsCritical ? _impactCrit : _impact, struck, isMirrored, StarStep, now);
                }

                ShowOverUnits(_assets.HitClip(hit.SkillId), struck, isMirrored, UpperStep, now);
            }
        }

        private void ShowHeals(float now)
        {
            _lit.Clear();
            var heals = _events.Heals;
            for (int i = 0; i < heals.Count; i++)
            {
                var heal = heals[i];
                // Only the living, as their flash: one healed and then killed in the same tick just falls.
                if (!heal.IsRegeneration && !heal.IsOverTime && _units.TryGetView(heal.Target, out var view) && _lit.Add(heal.Target))
                {
                    ShowLightOn(view, _heal, now);
                }
            }
        }

        private void ShowMana(float now)
        {
            _lit.Clear();
            var restores = _events.Restores;
            for (int i = 0; i < restores.Count; i++)
            {
                var restore = restores[i];
                if (!restore.IsRegeneration && _units.TryGetView(restore.Target, out var view) && _lit.Add(restore.Target))
                {
                    ShowLightOn(view, _mana, now);
                }
            }
        }

        private void ShowLandings(float now)
        {
            var landings = _units.Landings;
            for (int i = 0; i < landings.Count; i++)
            {
                var landing = landings[i];
                ShowLightOn(landing.View, _assets.LandingClip(landing.EffectId), now);
            }
        }

        /// <summary>A light on a unit, where its feet are drawn now; it stays there, as every effect.</summary>
        private void ShowLightOn(UnitView view, AreaClip? clip, float now)
        {
            if (clip != null)
            {
                ShowArea(clip, view.Position, false, now);
            }
        }

        private void ShowRises(float now)
        {
            var rises = _events.Rises;
            for (int i = 0; i < rises.Count; i++)
            {
                ShowOverUnits(_rise, _projection.ToView(rises[i].Position - _watched.Origin), false, UpperStep, now);
            }
        }

        private void ShowDebris(float now)
        {
            var axes = _projection.Axes();
            var hits = _events.Hits;
            for (int i = 0; i < hits.Count; i++)
            {
                var hit = hits[i];
                // It never touched the body.
                if (hit.IsParried)
                {
                    continue;
                }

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
                if (!hit.IsBlocked)
                {
                    ShowDebris(hit.IsCritical ? _bloodCrit : NextBlood(), StruckPoint(feet, look), isMirrored, now);
                }

                // Water doesn't dust: who moves there splashes (WaterSteps).
                if (!IsInShallows(feet, axes))
                {
                    ShowDebris(_dust, feet, isMirrored, now);
                }
            }

            var heals = _events.Heals;
            for (int i = 0; i < heals.Count; i++)
            {
                var heal = heals[i];
                if (heal.IsOverTime && _units.TryGetView(heal.Target, out var view))
                {
                    ShowDebris(_assets.TickClip(heal.EffectId), view.Position, false, now);
                }
            }
        }

        private bool IsInShallows(Vector3 feet, in ViewAxes axes)
        {
            return _waters.TryGetShallow(axes.ToLocal(feet), out _);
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

        /// <summary>The middle of the shield as it is drawn now, in the view root's space; for a unit drawn without one, where any hit lands.</summary>
        private Vector3 ShieldPoint(Entity unit, Vector3 struck)
        {
            return _units.TryGetDrawn(unit, out var view) && IsDrawn(view, UnitLayer.OffHand) ? MiddleOf(view, UnitLayer.OffHand) : struck;
        }

        /// <summary>Midway between the two swords as they are drawn now; for a unit drawn without both, where any hit lands.</summary>
        private Vector3 SwordsPoint(Entity unit, Vector3 struck)
        {
            return _units.TryGetDrawn(unit, out var view) && IsDrawn(view, UnitLayer.MainHand) && IsDrawn(view, UnitLayer.OffHand)
                ? (MiddleOf(view, UnitLayer.MainHand) + MiddleOf(view, UnitLayer.OffHand)) / 2f
                : struck;
        }

        private bool IsDrawn(UnitView view, UnitLayer layer) => view.Renderers[(int)layer].enabled;

        /// <summary>In the view root's space. A gear sheet's frames are cut to what they show, so a frame's middle is the item's.</summary>
        private Vector3 MiddleOf(UnitView view, UnitLayer layer)
        {
            return view.Position + Vector3.Scale(view.Renderers[(int)layer].sprite.bounds.center, view.Layers.localScale);
        }

        /// <summary>Whether the hit drives to the left of the screen; straight up or down is neither side.</summary>
        private bool IsBlownLeft(in HitEvent hit, Vector3 feet)
        {
            return _ways.Of(hit, feet).x < -SideThreshold;
        }

        /// <param name="step">How far above the debris it is drawn.</param>
        private void ShowOverUnits(SpriteClip? clip, Vector3 place, bool isMirrored, int step, float now)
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
            if (_count < limit && clip != null)
            {
                Start(clip.Frames, clip.FramesPerSecond, place, isMirrored, layer, order, true, now);
            }
        }

        /// <param name="isCounted">False for a part of an effect that another object already counts for.</param>
        private void Start(Sprite[] frames, float framesPerSecond, Vector3 place, bool isMirrored, int layer, int order, bool isCounted, float now)
        {
            var view = _pool.Get();
            view.Frames = frames;
            view.FramesPerSecond = framesPerSecond;
            view.IsCounted = isCounted;
            view.StartTime = now;
            view.Frame = 0;
            view.Root.transform.localPosition = place;
            view.Renderer.sprite = frames[0];
            if (view.Renderer.flipX != isMirrored)
            {
                view.Renderer.flipX = isMirrored;
            }

            // The view may have shown an effect of another layer before.
            if (view.Renderer.sortingLayerID != layer)
            {
                view.Renderer.sortingLayerID = layer;
            }

            if (view.Renderer.sortingOrder != order)
            {
                view.Renderer.sortingOrder = order;
            }

            var material = layer == _groundLayer ? _config.GroundAreaMaterial : layer == _unitLayer ? _sortedMaterial.Material : view.OwnMaterial;
            if (view.Renderer.sharedMaterial != material)
            {
                view.Renderer.sharedMaterial = material;
            }

            _active.Add(view);
            _count += isCounted ? 1 : 0;
        }

        /// <summary>Shows each object's frame of now and releases the ones that are over.</summary>
        private void Animate(float now)
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var view = _active[i];
                int frame = _player.PassingFrame(view.Frames.Length, view.FramesPerSecond, now - view.StartTime);
                if (frame < 0)
                {
                    ReleaseAt(i);
                }
                else if (frame != view.Frame)
                {
                    // A strip holds the same empty sprite for as long as nothing of the effect is on it.
                    if (!ReferenceEquals(view.Frames[frame], view.Frames[view.Frame]))
                    {
                        view.Renderer.sprite = view.Frames[frame];
                    }

                    view.Frame = frame;
                }
            }
        }

        /// <summary>Releases the active object at <paramref name="index"/>; the last one takes its place (order doesn't matter).</summary>
        private void ReleaseAt(int index)
        {
            _count -= _active[index].IsCounted ? 1 : 0;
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
            _count = 0;
        }

        private SpriteClip? Filled(SpriteClip clip)
        {
            return clip.IsComplete ? clip : null;
        }

        private AreaClip? Filled(AreaClip clip)
        {
            return clip.IsComplete ? clip : null;
        }

        private HitEffectView Create()
        {
            var root = new GameObject("HitEffect");
            root.transform.SetParent(_scene.ViewRoot, false);
            var renderer = root.AddComponent<SpriteRenderer>();
            renderer.sortingLayerID = _overlayLayer;
            // Of a strip it says where it stands among the units.
            renderer.spriteSortPoint = SpriteSortPoint.Pivot;
            return new HitEffectView(root, renderer);
        }
    }
}
