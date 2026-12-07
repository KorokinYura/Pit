using System;
using System.Collections.Generic;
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
    /// with a health bar. A unit gets a view when it appears and loses it when it leaves the query (dead, destroyed,
    /// moved away, or the watched location changed); views are keyed by <see cref="Entity"/>, so a reused entity index
    /// is a new view. Reads the world only: one read-only query, plus each character's group (GroupMember, read from the
    /// same chunks) for picking.
    /// </summary>
    public sealed class UnitViews : IDisposable
    {
        private readonly EntityManager _entityManager;
        private readonly WatchedLocation _watched;
        private readonly IsoProjection _projection;
        private readonly TickClock _clock;
        private readonly UnitViewFactory _factory;
        private readonly PresentationConfig _config;
        private readonly EntityQuery _query;
        private readonly EntityViewSet<UnitView> _views;
        private readonly List<VisibleUnit> _visible = new List<VisibleUnit>();

        public UnitViews(World world, WatchedLocation watched, IsoProjection projection, TickClock clock, UnitViewFactory factory, PresentationConfig config, ViewDestroyer destroyer)
        {
            _entityManager = world.EntityManager;
            _watched = watched;
            _projection = projection;
            _clock = clock;
            _factory = factory;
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

        /// <summary>Call after <see cref="WatchedLocation.Refresh"/> and <see cref="TickClock.Observe"/> of the same frame.</summary>
        public void Sync(float now)
        {
            _visible.Clear();
            _views.BeginFrame();
            if (_watched.IsLocation)
            {
                Draw(_clock.Alpha(now));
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
        private void Draw(float alpha)
        {
            _views.SelectLocation(_watched.Index);

            // Read-only access on the main thread after the simulation: finish any job still writing what is read.
            _query.CompleteDependency();
            _entityManager.CompleteDependencyBeforeRO<GroupMember>();
            _entityManager.CompleteDependencyBeforeRO<Dead>();
            var entityHandle = _entityManager.GetEntityTypeHandle();
            var transformHandle = _entityManager.GetComponentTypeHandle<LocalTransform>(true);
            var teamHandle = _entityManager.GetComponentTypeHandle<Team>(true);
            var radiusHandle = _entityManager.GetComponentTypeHandle<BodyRadius>(true);
            var healthHandle = _entityManager.GetComponentTypeHandle<Health>(true);
            var statsHandle = _entityManager.GetComponentTypeHandle<FinalStats>(true);
            var groupHandle = _entityManager.GetComponentTypeHandle<GroupMember>(true);
            var deadHandle = _entityManager.GetComponentTypeHandle<Dead>(true);
            using var chunks = _query.ToArchetypeChunkArray(Allocator.Temp);
            foreach (var chunk in chunks)
            {
                var entities = chunk.GetNativeArray(entityHandle);
                var transforms = chunk.GetNativeArray(ref transformHandle);
                var teams = chunk.GetNativeArray(ref teamHandle);
                var radii = chunk.GetNativeArray(ref radiusHandle);
                var healths = chunk.GetNativeArray(ref healthHandle);
                var stats = chunk.GetNativeArray(ref statsHandle);
                bool isCharacter = chunk.Has<Character>();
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
                    var view = Follow(entity, position, teams[i].Value, radii[i].Value, out bool isNew);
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
        /// The unit's view with its tick positions up to date: a new view stands at the newest position; on a new tick the
        /// newest position becomes Current and the old Current becomes Previous, unless the unit jumped farther than the
        /// snap distance (sent in, respawned), which puts both at the newest position.
        /// </summary>
        private UnitView Follow(Entity entity, float2 position, TeamKind team, float radius, out bool isNew)
        {
            uint tick = _clock.Tick;
            var view = _views.Get(entity, out isNew);
            if (isNew)
            {
                _factory.Apply(view, team, radius);
                view.Previous = position;
                view.Current = position;
                view.Tick = tick;
                return view;
            }

            if (view.Tick != tick)
            {
                bool isJump = math.distance(view.Current, position) > _config.SnapDistance;
                view.Previous = isJump ? position : view.Current;
                view.Current = position;
                view.Tick = tick;
            }

            return view;
        }

        private float CalculateHealthFraction(Health health, FinalStats stats)
        {
            int maxHp = stats.Value.MaxHp;
            return maxHp > 0 ? math.saturate((float)health.Current / maxHp) : 0f;
        }
    }
}
