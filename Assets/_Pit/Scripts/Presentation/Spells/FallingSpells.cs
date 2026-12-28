using System;
using Pit.Commands;
using Pit.Presentation.Map;
using Pit.Presentation.Units;
using Pit.Sim.Combat;
using Pit.Sim.Locations;
using Pit.Sim.Units;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Profiling;
using UnityEngine;

namespace Pit.Presentation.Spells
{
    /// <summary>
    /// Draws where a spell cast now will fall from above, from the pool: a circle on the ground through the whole cast
    /// (SkillAsset.CastCircle) and what falls on it in the last moments (SkillAsset.FallClip), over exactly when the area lands
    /// and its own clip starts (Hits.HitEffects). Both lie at the place the swing aims at (Swing.Aim), gliding between the newest
    /// two ticks as the target does, and are gone in the first frame without the swing, whatever ended it. Asked every frame, it
    /// reads the swings only on a new tick, on a change of the watched location and after the save's load (<see cref="LoadStatus"/>);
    /// between them it plays and moves the views it holds. Reads the world only through read-only queries.
    /// </summary>
    public sealed class FallingSpells : IDisposable
    {
        private readonly EntityManager _entityManager;
        private readonly WatchedLocation _watched;
        private readonly IsoProjection _projection;
        private readonly TickClock _clock;
        private readonly PresentationScene _scene;
        private readonly PresentationConfig _config;
        private readonly ContentAssetIndex _assets;
        private readonly SortedSpriteMaterial _sortedMaterial;
        private readonly LoadStatus _load;
        private readonly ClipPlayer _player = default;
        private readonly EntityQuery _query;
        private readonly EntityViewSet<FallingSpellView> _views;
        private readonly ProfilerMarker _syncMarker = new ProfilerMarker("Pit.FallingSpells.Sync");
        // The first walk is owed.
        private bool _hasWalked;
        private bool _hasSeenLoad;

        public FallingSpells(World world, WatchedLocation watched, IsoProjection projection, TickClock clock, PresentationScene scene, PresentationConfig config, ContentAssetIndex assets, SortedSpriteMaterial sortedMaterial, LoadStatus load, ViewDestroyer destroyer)
        {
            _entityManager = world.EntityManager;
            _watched = watched;
            _projection = projection;
            _clock = clock;
            _scene = scene;
            _config = config;
            _assets = assets;
            _sortedMaterial = sortedMaterial;
            _load = load;
            // Owned by the world and disposed with it.
            _query = _entityManager.CreateEntityQuery(new EntityQueryDesc
            {
                All = new[] { ComponentType.ReadOnly<Swing>(), ComponentType.ReadOnly<LocationId>() },
                None = new[] { ComponentType.ReadOnly<Dead>() },
            });
            _views = new EntityViewSet<FallingSpellView>(_query, Create, destroyer);
        }

        /// <summary>The casts drawn now.</summary>
        public int Count => _views.Count;

        public bool TryGetView(Entity caster, out FallingSpellView view)
        {
            return _views.TryGet(caster, out view);
        }

        /// <summary>Call after <see cref="WatchedLocation.Refresh"/> and <see cref="TickClock.Observe"/> of the same frame.</summary>
        public void Sync(float now)
        {
            using var marker = _syncMarker.Auto();
            if (!_hasWalked || _clock.IsNewTick || _watched.Changed || _load.IsDone != _hasSeenLoad)
            {
                Walk(now);
            }

            if (_views.Count > 0)
            {
                Draw(now);
            }
        }

        /// <summary>Destroys every view; the container calls it when the scope goes.</summary>
        public void Dispose()
        {
            _views.Dispose();
        }

        /// <summary>Which casts are drawn and where they aim; a view whose cast isn't found goes.</summary>
        private void Walk(float now)
        {
            _hasWalked = true;
            _hasSeenLoad = _load.IsDone;
            _views.BeginFrame();
            if (_watched.IsLocation)
            {
                ReadSwings(now);
            }

            _views.EndFrame();
        }

        private void ReadSwings(float now)
        {
            _views.SelectLocation(_watched.Index);

            // Read-only access on the main thread after the simulation: finish any job still writing what is read.
            _query.CompleteDependency();
            var entityHandle = _entityManager.GetEntityTypeHandle();
            var swingHandle = _entityManager.GetComponentTypeHandle<Swing>(true);
            var deadHandle = _entityManager.GetComponentTypeHandle<Dead>(true);
            using var chunks = _query.ToArchetypeChunkArray(Allocator.Temp);
            foreach (var chunk in chunks)
            {
                var entities = chunk.GetNativeArray(entityHandle);
                var swings = chunk.GetNativeArray(ref swingHandle);
                for (int i = 0; i < chunk.Count; i++)
                {
                    if (chunk.IsComponentEnabled(ref swingHandle, i) && !chunk.IsComponentEnabled(ref deadHandle, i))
                    {
                        Read(entities[i], swings[i], now);
                    }
                }
            }
        }

        private void Read(Entity caster, in Swing swing, float now)
        {
            // Not begun yet: the time since its start would wrap around. A later hit of one use has no cast of its own.
            if (_clock.Tick < swing.StartTick || swing.HitIndex > 0 || swing.ImpactTick <= swing.StartTick)
            {
                return;
            }

            var circle = _assets.CastCircle(swing.SkillId);
            var fall = _assets.FallClip(swing.SkillId);
            if (circle == null && fall == null)
            {
                return;
            }

            var place = swing.Aim.Place - _watched.Origin;
            var view = _views.Get(caster, out bool isNew);
            if (isNew || view.SwingStart != swing.StartTick)
            {
                (view.CircleClip, view.FallClip) = (circle, fall);
                Start(view, swing, place, now);
            }
            else if (view.Tick != _clock.Tick)
            {
                Follow(view, place);
            }
        }

        /// <summary>Every frame: the views held, at their frame and between their two places.</summary>
        private void Draw(float now)
        {
            var axes = _projection.Axes();
            float alpha = _clock.Alpha(now);
            foreach (var (_, view) in _views)
            {
                Play(view, now - view.CastStart);
                var position = axes.PlaceOf(math.lerp(view.Previous, view.Current, alpha));
                if (!position.Equals(view.Position))
                {
                    view.Root.transform.localPosition = position;
                    view.Position = position;
                }
            }
        }

        /// <summary>A cast first seen now, as far as it has come; whatever the view showed before is off.</summary>
        private void Start(FallingSpellView view, in Swing swing, float2 place, float now)
        {
            view.SwingStart = swing.StartTick;
            view.CastStart = now - _clock.SecondsOf(_clock.Tick - swing.StartTick);
            view.CastSeconds = _clock.SecondsOf(swing.ImpactTick - swing.StartTick);
            view.Previous = place;
            view.Current = place;
            view.Tick = _clock.Tick;
            view.CircleFrame = -1;
            view.FallFrame = -1;
            view.Circle.enabled = view.CircleClip != null;
            view.Fall.enabled = false;
        }

        /// <summary>On a new tick the newest place becomes Current and the old one Previous, unless the target jumped, as a unit's view does (UnitViews).</summary>
        private void Follow(FallingSpellView view, float2 place)
        {
            view.Previous = math.distance(view.Current, place) > _config.SnapDistance ? place : view.Current;
            view.Current = place;
            view.Tick = _clock.Tick;
        }

        /// <summary>Both frames this long after the cast's start, written only when they changed.</summary>
        private void Play(FallingSpellView view, float elapsed)
        {
            if (view.CircleClip is { } circle)
            {
                int frame = _player.ShareFrame(circle.Length, elapsed / view.CastSeconds);
                if (frame != view.CircleFrame)
                {
                    view.Circle.sprite = circle[frame];
                    view.CircleFrame = frame;
                }
            }

            if (view.FallClip is not { } fall)
            {
                return;
            }

            float falling = elapsed - (view.CastSeconds - fall.Frames.Length / fall.FramesPerSecond);
            if (falling < 0f)
            {
                return;
            }

            // Held on its last frame until the hit is seen, which may be a frame late.
            int fallFrame = _player.OnceFrame(fall.Frames.Length, fall.FramesPerSecond, falling);
            if (fallFrame != view.FallFrame)
            {
                view.Fall.sprite = fall.Frames[fallFrame];
                view.Fall.enabled = true;
                view.FallFrame = fallFrame;
            }
        }

        private FallingSpellView Create()
        {
            var root = new GameObject("FallingSpell");
            root.transform.SetParent(_scene.ViewRoot, false);
            var circle = CreateSprite("Circle", root, _config.GroundLayer, _config.AimOrder, _config.GroundAreaMaterial);
            var fall = CreateSprite("Fall", root, _config.UnitLayer, 0, _sortedMaterial.Material);
            // Among the units by the place it falls on, not by the middle of its picture in the air.
            fall.spriteSortPoint = SpriteSortPoint.Pivot;
            return new FallingSpellView(root, circle, fall);
        }

        private SpriteRenderer CreateSprite(string name, GameObject root, string layer, int order, Material material)
        {
            var renderer = new GameObject(name).AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(root.transform, false);
            renderer.sortingLayerName = layer;
            renderer.sortingOrder = order;
            renderer.sharedMaterial = material;
            return renderer;
        }
    }
}
