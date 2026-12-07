using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Pit.ContentAssets;
using Pit.Presentation.Map;
using Pit.Sim.Locations;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;

namespace Pit.Presentation.Units
{
    /// <summary>
    /// Draws the living units of the watched location as pooled views, each drawn between its two newest tick positions,
    /// with its class's or enemy's look, facing where it moves and playing idle or walk, and a health bar. A unit gets a
    /// view when it appears and loses it when it leaves the query (dead, destroyed, moved away, or the watched location
    /// changed); views are keyed by <see cref="Entity"/>, so a reused entity index is a new view. Reads the world only: one read-only query, plus each character's group (GroupMember) for picking and
    /// its class (Character) or enemy definition (EnemyUnit) for its look, read from the same chunks.
    /// </summary>
    public sealed class UnitViews : IDisposable
    {
        private readonly EntityManager _entityManager;
        private readonly WatchedLocation _watched;
        private readonly IsoProjection _projection;
        private readonly TickClock _clock;
        private readonly UnitViewFactory _factory;
        private readonly UnitLooks _looks;
        private readonly UnitAnimator _animator;
        private readonly PresentationConfig _config;
        private readonly EntityQuery _query;
        private readonly EntityViewSet<UnitView> _views;
        private readonly List<VisibleUnit> _visible = new List<VisibleUnit>();

        public UnitViews(World world, WatchedLocation watched, IsoProjection projection, TickClock clock, UnitViewFactory factory, UnitLooks looks, UnitAnimator animator, PresentationConfig config, ViewDestroyer destroyer)
        {
            _entityManager = world.EntityManager;
            _watched = watched;
            _projection = projection;
            _clock = clock;
            _factory = factory;
            _looks = looks;
            _animator = animator;
            _config = config;
            // Owned by the world and disposed with it. Dead is enableable: a living unit has it disabled, which None matches.
            _query = _entityManager.CreateEntityQuery(new EntityQueryDesc
            {
                All = new[]
                {
                    ComponentType.ReadOnly<LocalTransform>(),
                    ComponentType.ReadOnly<Team>(),
                    ComponentType.ReadOnly<BodyRadius>(),
                    ComponentType.ReadOnly<Health>(),
                    ComponentType.ReadOnly<FinalStats>(),
                    ComponentType.ReadOnly<LocationId>(),
                },
                None = new[] { ComponentType.ReadOnly<Dead>() },
            });
            _views = new EntityViewSet<UnitView>(_query, _factory.Create, destroyer);
        }

        /// <summary>The watched location's living units as of the newest tick; empty in the hub view.</summary>
        public IReadOnlyList<VisibleUnit> Visible => _visible;

        /// <summary>Where a unit's view is drawn this frame, in the view root's space (as <see cref="IsoProjection.ToView"/>).</summary>
        public bool TryGetViewPosition(Entity unit, out Vector3 viewPosition)
        {
            if (_views.TryGet(unit, out var view))
            {
                viewPosition = view.Root.transform.localPosition;
                return true;
            }

            viewPosition = default;
            return false;
        }

        /// <summary>The view drawn for a unit this frame, if it has one.</summary>
        public bool TryGetView(Entity unit, [MaybeNullWhen(false)] out UnitView view)
        {
            return _views.TryGet(unit, out view);
        }

        /// <summary>Call after <see cref="WatchedLocation.Refresh"/> and <see cref="TickClock.Observe"/> of the same frame.</summary>
        public void Sync(float now)
        {
            _visible.Clear();
            _views.BeginFrame();
            if (_watched.IsLocation)
            {
                Draw(now, _clock.Alpha(now));
            }

            _views.EndFrame();
        }

        /// <summary>Destroys every unit view; the container calls it when the scope goes.</summary>
        public void Dispose()
        {
            _views.Dispose();
        }

        /// <summary>
        /// Reads each chunk of the watched location's living units once (Dead is enableable, so a chunk can hold dead units
        /// too, skipped here as the query's None skips them) and writes to a view only the values that changed.
        /// </summary>
        private void Draw(float now, float alpha)
        {
            _views.SelectLocation(_watched.Index);

            // Read-only access on the main thread after the simulation: finish any job still writing what is read.
            _query.CompleteDependency();
            _entityManager.CompleteDependencyBeforeRO<GroupMember>();
            _entityManager.CompleteDependencyBeforeRO<Dead>();
            _entityManager.CompleteDependencyBeforeRO<Character>();
            _entityManager.CompleteDependencyBeforeRO<EnemyUnit>();
            var entityHandle = _entityManager.GetEntityTypeHandle();
            var transformHandle = _entityManager.GetComponentTypeHandle<LocalTransform>(true);
            var teamHandle = _entityManager.GetComponentTypeHandle<Team>(true);
            var radiusHandle = _entityManager.GetComponentTypeHandle<BodyRadius>(true);
            var healthHandle = _entityManager.GetComponentTypeHandle<Health>(true);
            var statsHandle = _entityManager.GetComponentTypeHandle<FinalStats>(true);
            var groupHandle = _entityManager.GetComponentTypeHandle<GroupMember>(true);
            var deadHandle = _entityManager.GetComponentTypeHandle<Dead>(true);
            var characterHandle = _entityManager.GetComponentTypeHandle<Character>(true);
            var enemyHandle = _entityManager.GetComponentTypeHandle<EnemyUnit>(true);
            // Read once per frame: a view's move per tick is mapped through them instead of projecting two positions.
            var axes = _projection.Axes();
            using var chunks = _query.ToArchetypeChunkArray(Allocator.Temp);
            foreach (var chunk in chunks)
            {
                var entities = chunk.GetNativeArray(entityHandle);
                var transforms = chunk.GetNativeArray(ref transformHandle);
                var teams = chunk.GetNativeArray(ref teamHandle);
                var radii = chunk.GetNativeArray(ref radiusHandle);
                var healths = chunk.GetNativeArray(ref healthHandle);
                var stats = chunk.GetNativeArray(ref statsHandle);
                bool isCharacter = chunk.Has(ref characterHandle);
                var characters = isCharacter ? chunk.GetNativeArray(ref characterHandle) : default;
                bool isEnemy = chunk.Has(ref enemyHandle);
                var enemies = isEnemy ? chunk.GetNativeArray(ref enemyHandle) : default;
                bool hasGroup = chunk.Has(ref groupHandle);
                var groups = hasGroup ? chunk.GetNativeArray(ref groupHandle) : default;
                for (int i = 0; i < chunk.Count; i++)
                {
                    // False also in a chunk without Dead.
                    if (chunk.IsComponentEnabled(ref deadHandle, i))
                    {
                        continue;
                    }

                    var entity = entities[i];
                    var position = transforms[i].Position.xy - _watched.Origin;
                    var view = _views.Get(entity, out bool isNew);
                    if (isNew)
                    {
                        var look = isCharacter ? _looks.ForClass(characters[i].ClassId) : isEnemy ? _looks.ForEnemy(enemies[i].DefinitionId) : _looks.Fallback;
                        Start(view, entity.Index, look, position, now);
                    }
                    else if (view.Tick != _clock.Tick)
                    {
                        Follow(view, position, now, axes);
                    }

                    _animator.Animate(view, now);
                    var viewPosition = _projection.ToView(math.lerp(view.Previous, view.Current, alpha));
                    if (isNew || !viewPosition.Equals(view.Position))
                    {
                        view.Root.transform.localPosition = viewPosition;
                        view.Position = viewPosition;
                    }

                    float healthFraction = CalculateHealthFraction(healths[i], stats[i]);
                    if (isNew || healthFraction != view.HealthFraction)
                    {
                        view.HealthFill.localScale = new Vector3(healthFraction, 1f, 1f);
                        view.HealthFraction = healthFraction;
                    }

                    var group = hasGroup ? groups[i].Group : Entity.Null;
                    _visible.Add(new VisibleUnit(entity, position, radii[i].Value, teams[i].Value, isCharacter, group));
                }
            }
        }

        /// <summary>
        /// A view just taken for a unit: styled for its look, standing at the newest position, facing front right, idle
        /// (its loop phase from the entity index).
        /// </summary>
        private void Start(UnitView view, int entityIndex, BodyLook look, float2 position, float now)
        {
            _factory.Apply(view, look);
            view.Previous = position;
            view.Current = position;
            view.Tick = _clock.Tick;
            _animator.Begin(view, entityIndex, now);
        }

        /// <summary>
        /// On a new tick the newest position becomes Current and the old Current becomes Previous, unless the unit jumped
        /// farther than the snap distance (sent in, respawned), which puts both at the newest position. The drawn move per
        /// tick between the two then sets the facing and the clip (<see cref="UnitAnimator.Move"/>). Measured across
        /// ticks, not frames, so the interpolation within a tick never flickers walk and idle.
        /// </summary>
        private void Follow(UnitView view, float2 position, float now, ViewAxes axes)
        {
            uint tick = _clock.Tick;
            uint ticks = math.max(tick - view.Tick, 1u);
            bool isJump = math.distance(view.Current, position) > _config.SnapDistance;
            view.Previous = isJump ? position : view.Current;
            view.Current = position;
            view.Tick = tick;
            _animator.Move(view, axes.ToView((view.Current - view.Previous) / ticks), axes.ScreenTile, now);
        }

        private float CalculateHealthFraction(Health health, FinalStats stats)
        {
            int maxHp = stats.Value.MaxHp;
            return maxHp > 0 ? math.saturate((float)health.Current / maxHp) : 0f;
        }
    }
}
