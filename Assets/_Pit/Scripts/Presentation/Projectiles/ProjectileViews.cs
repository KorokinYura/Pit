using System;
using Pit.ContentAssets;
using Pit.Presentation.Map;
using Pit.Presentation.Units;
using Pit.Sim.Combat;
using Pit.Sim.Locations;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Profiling;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.Rendering;

namespace Pit.Presentation.Projectiles
{
    /// <summary>
    /// Draws every projectile of the watched location with its skill's loop, from the pool: the sprite alone, without a
    /// shadow, a bar or a name, <see cref="PresentationConfig.ProjectileHeight"/> above the ground and turned along its way
    /// on the screen. It glides between the newest two ticks as the units do, so it is over its target at the end of its last
    /// step. A shot of an effect starts where it waited over the head (<see cref="EffectAsset.WaitingShots"/>) and comes down to
    /// that height on its way. The next tick lands the hit and destroys it, and its view goes on the frame that shows the hit's
    /// number. It sorts with the units by the ground under it, and a prop in front hides it: props fade for units only. Reads
    /// the world only through read-only queries.
    /// </summary>
    public sealed class ProjectileViews : IDisposable
    {
        private readonly EntityManager _entityManager;
        private readonly WatchedLocation _watched;
        private readonly IsoProjection _projection;
        private readonly TickClock _clock;
        private readonly PresentationScene _scene;
        private readonly PresentationConfig _config;
        private readonly ContentAssetIndex _assets;
        private readonly SortedSpriteMaterial _sortedMaterial;
        private readonly ClipPlayer _player = default;
        private readonly EntityQuery _query;
        private readonly EntityViewSet<ProjectileView> _views;
        private readonly ProfilerMarker _syncMarker = new ProfilerMarker("Pit.ProjectileViews.Sync");

        public ProjectileViews(World world, WatchedLocation watched, IsoProjection projection, TickClock clock, PresentationScene scene, PresentationConfig config, ContentAssetIndex assets, SortedSpriteMaterial sortedMaterial, ViewDestroyer destroyer)
        {
            _entityManager = world.EntityManager;
            _watched = watched;
            _projection = projection;
            _clock = clock;
            _scene = scene;
            _config = config;
            _assets = assets;
            _sortedMaterial = sortedMaterial;
            // Owned by the world and disposed with it.
            _query = _entityManager.CreateEntityQuery(
                ComponentType.ReadOnly<Projectile>(),
                ComponentType.ReadOnly<LocalTransform>(),
                ComponentType.ReadOnly<PhysicsVelocity>(),
                ComponentType.ReadOnly<LocationId>());
            _views = new EntityViewSet<ProjectileView>(_query, Create, destroyer);
        }

        /// <summary>The projectiles drawn now.</summary>
        public int Count => _views.Count;

        /// <summary>Of every projectile's sprite over its root, in the view's space.</summary>
        private Vector2 UsualHeight => new Vector2(0f, _config.ProjectileHeight * _scene.Grid.cellSize.x);

        /// <summary>Call after <see cref="WatchedLocation.Refresh"/> and <see cref="TickClock.Observe"/> of the same frame.</summary>
        public void Sync(float now)
        {
            using var marker = _syncMarker.Auto();
            _views.BeginFrame();
            // Most frames nothing flies anywhere.
            if (_watched.IsLocation && !_query.IsEmptyIgnoreFilter)
            {
                Draw(_clock.Alpha(now), now);
            }

            _views.EndFrame();
        }

        /// <summary>Destroys every projectile view; the container calls it when the scope goes.</summary>
        public void Dispose()
        {
            _views.Dispose();
        }

        private void Draw(float alpha, float now)
        {
            _views.SelectLocation(_watched.Index);

            // Read-only access on the main thread after the simulation: finish any job still writing what is read.
            _query.CompleteDependency();
            var entityHandle = _entityManager.GetEntityTypeHandle();
            var projectileHandle = _entityManager.GetComponentTypeHandle<Projectile>(true);
            var transformHandle = _entityManager.GetComponentTypeHandle<LocalTransform>(true);
            var velocityHandle = _entityManager.GetComponentTypeHandle<PhysicsVelocity>(true);
            var axes = _projection.Axes();
            using var chunks = _query.ToArchetypeChunkArray(Allocator.Temp);
            foreach (var chunk in chunks)
            {
                var entities = chunk.GetNativeArray(entityHandle);
                var projectiles = chunk.GetNativeArray(ref projectileHandle);
                var transforms = chunk.GetNativeArray(ref transformHandle);
                var velocities = chunk.GetNativeArray(ref velocityHandle);
                for (int i = 0; i < chunk.Count; i++)
                {
                    var view = _views.Get(entities[i], out bool isNew);
                    if (isNew)
                    {
                        Start(view, projectiles[i], PlaceOf(transforms[i]), velocities[i].Linear.xy, axes, now);
                    }
                    else if (view.Tick != _clock.Tick)
                    {
                        Follow(view, projectiles[i], PlaceOf(transforms[i]), axes);
                    }

                    Play(view, now);
                    var viewPosition = axes.PlaceOf(math.lerp(view.Previous, view.Current, alpha));
                    if (isNew || !viewPosition.Equals(view.Position))
                    {
                        view.Root.transform.localPosition = viewPosition;
                        view.Position = viewPosition;
                    }

                    ShowLift(view, view.Rest * math.lerp(view.PreviousLift, view.CurrentLift, alpha));
                }
            }
        }

        private float2 PlaceOf(in LocalTransform transform)
        {
            return transform.Position.xy - _watched.Origin;
        }

        /// <summary>
        /// A view just taken. A projectile leaves its shooter and flies its first step in one tick, so it is never seen where it
        /// started: its last step, taken back along its velocity, says where it was a tick ago, and the arrow leaves the bow
        /// instead of appearing a step away from it.
        /// </summary>
        private void Start(ProjectileView view, in Projectile projectile, float2 place, float2 velocity, ViewAxes axes, float now)
        {
            var clip = _assets.ProjectileClip(projectile.SkillId);
            view.Clip = clip;
            view.ClipStart = now;
            view.Frame = 0;
            view.Sprite.sprite = clip?.Frames[0];
            // Whatever the projectile before flew like.
            view.Sprite.transform.localRotation = Quaternion.identity;
            view.Previous = place - velocity * _clock.SecondsOf(1);
            view.Current = place;
            view.Tick = _clock.Tick;
            view.Rest = RestOf(projectile);
            // It may have flown for some ticks before it was drawn, in a frame of several or in a location just watched.
            view.WayLength = WayLeft(view.Previous, projectile) + math.length(velocity) * _clock.SecondsOf(_clock.Tick - projectile.LaunchTick);
            view.PreviousLift = LiftAt(view, view.Previous, projectile);
            view.CurrentLift = LiftAt(view, place, projectile);
            Turn(view, axes);
        }

        /// <summary>Where the shot waited over its shooter's head, from the usual height; zero for one that no effect launched.</summary>
        private Vector2 RestOf(in Projectile projectile)
        {
            if (!_entityManager.HasBuffer<AwayShot>(projectile.Source))
            {
                return Vector2.zero;
            }

            foreach (var shot in _entityManager.GetBuffer<AwayShot>(projectile.Source, true))
            {
                if (shot.LaunchTick == projectile.LaunchTick && _assets.RestingPlace(shot.EffectId, shot.Place, projectile.SkillId) is { } place)
                {
                    return place - UsualHeight;
                }
            }

            return Vector2.zero;
        }

        /// <summary>The lift falls with the way left, so on the screen the shot flies straight at its target.</summary>
        private float LiftAt(ProjectileView view, float2 place, in Projectile projectile)
        {
            return view.Rest == Vector2.zero || view.WayLength <= 0f ? 0f : math.saturate(WayLeft(place, projectile) / view.WayLength);
        }

        private float WayLeft(float2 place, in Projectile projectile)
        {
            return math.distance(place, projectile.TargetPlace - _watched.Origin);
        }

        private void ShowLift(ProjectileView view, Vector2 lift)
        {
            if (!lift.Equals(view.Lift))
            {
                view.Sprite.transform.localPosition = UsualHeight + lift;
                view.Lift = lift;
            }
        }

        /// <summary>The loop's frame of now, written only when it changed; an arrow's one frame never does.</summary>
        private void Play(ProjectileView view, float now)
        {
            if (view.Clip is not { } clip)
            {
                return;
            }

            int frame = _player.LoopFrame(clip.Frames.Length, clip.FramesPerSecond, now - view.ClipStart);
            if (frame != view.Frame)
            {
                view.Sprite.sprite = clip.Frames[frame];
                view.Frame = frame;
            }
        }

        /// <summary>
        /// On a new tick the newest place becomes Current and the old one Previous, however far apart: a projectile never jumps,
        /// it is only fast, so several ticks in one frame are glided over too.
        /// </summary>
        private void Follow(ProjectileView view, in Projectile projectile, float2 place, ViewAxes axes)
        {
            view.Previous = view.Current;
            view.Current = place;
            view.PreviousLift = view.CurrentLift;
            // Never up again, however far its target runs.
            view.CurrentLift = math.min(view.PreviousLift, LiftAt(view, place, projectile));
            view.Tick = _clock.Tick;
            Turn(view, axes);
        }

        /// <summary>Along the drawn move of the tick, which the projection turns away from the move on the ground; one that didn't move keeps its turn.</summary>
        private void Turn(ProjectileView view, ViewAxes axes)
        {
            var way = axes.ToView(view.Current - view.Previous) + view.Rest * (view.CurrentLift - view.PreviousLift);
            if (way == Vector2.zero)
            {
                return;
            }

            view.Sprite.transform.localRotation = Quaternion.Euler(0f, 0f, math.degrees(math.atan2(way.y, way.x)));
        }

        private ProjectileView Create()
        {
            var root = new GameObject("Projectile");
            root.transform.SetParent(_scene.ViewRoot, false);
            // The lifted sprite sorts at the root, the ground under it, as a unit's layers do at its feet.
            root.AddComponent<SortingGroup>().sortingLayerName = _config.UnitLayer;
            var sprite = new GameObject("Sprite").AddComponent<SpriteRenderer>();
            sprite.transform.SetParent(root.transform, false);
            sprite.transform.localPosition = UsualHeight;
            sprite.sortingLayerName = _config.UnitLayer;
            sprite.sharedMaterial = _sortedMaterial.Material;
            return new ProjectileView(root, sprite);
        }
    }
}
