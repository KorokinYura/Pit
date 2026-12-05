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
    /// is a new view. Reads the world only: one read-only query, plus each character's group (GroupMember) for picking.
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

        public UnitViews(World world, WatchedLocation watched, IsoProjection projection, TickClock clock, UnitViewFactory factory, PresentationConfig config)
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
            _views = new EntityViewSet<UnitView>(_query, _factory.Create);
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

        private void Draw(float alpha)
        {
            _views.SelectLocation(_watched.Index);

            using var entities = _query.ToEntityArray(Allocator.Temp);
            using var transforms = _query.ToComponentDataArray<LocalTransform>(Allocator.Temp);
            using var teams = _query.ToComponentDataArray<Team>(Allocator.Temp);
            using var radii = _query.ToComponentDataArray<BodyRadius>(Allocator.Temp);
            using var healths = _query.ToComponentDataArray<Health>(Allocator.Temp);
            using var stats = _query.ToComponentDataArray<FinalStats>(Allocator.Temp);
            for (int i = 0; i < entities.Length; i++)
            {
                var entity = entities[i];
                var position = transforms[i].Position.xy - _watched.Origin;
                var view = Follow(entity, position, teams[i].Value, radii[i].Value);
                view.Root.transform.localPosition = _projection.ToView(math.lerp(view.Previous, view.Current, alpha));
                view.HealthFill.localScale = new Vector3(CalculateHealthFraction(healths[i], stats[i]), 1f, 1f);

                bool isCharacter = _entityManager.HasComponent<Character>(entity);
                var group = _entityManager.HasComponent<GroupMember>(entity) ? _entityManager.GetComponentData<GroupMember>(entity).Group : Entity.Null;
                _visible.Add(new VisibleUnit(entity, position, radii[i].Value, teams[i].Value, isCharacter, group));
            }
        }

        /// <summary>
        /// The unit's view with its tick positions up to date: a new view stands at the newest position; on a new tick the
        /// newest position becomes Current and the old Current becomes Previous, unless the unit jumped farther than the
        /// snap distance (sent in, respawned), which puts both at the newest position.
        /// </summary>
        private UnitView Follow(Entity entity, float2 position, TeamKind team, float radius)
        {
            uint tick = _clock.Tick;
            var view = _views.Get(entity, out bool isNew);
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
