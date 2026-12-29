using System;
using System.Collections.Generic;
using Pit.Presentation.Map;
using Pit.Sim.Locations;
using Unity.Collections;
using Unity.Entities;
using Unity.Profiling;
using Unity.Transforms;
using UnityEngine;

namespace Pit.Presentation.Units
{
    /// <summary>
    /// Draws the watched location's NPCs (<see cref="Npc"/>) with the units' views, looks and idle clip: sorted and shadowed as units
    /// are, but without a health bar and never among the units, so no prop turns see-through for one and only <see cref="Input.NpcPointer"/> finds one under a click. An NPC
    /// never moves, so the world is read and the views are placed only when the watched location changed; every other frame only
    /// plays the clips. Views come from a pool of its own. Reads the world only.
    /// </summary>
    public sealed class NpcViews : IDisposable
    {
        private readonly WatchedLocation _watched;
        private readonly IsoProjection _projection;
        private readonly UnitViewFactory _factory;
        private readonly UnitStyler _styler;
        private readonly UnitAnimator _animator;
        private readonly PresentationConfig _config;
        private readonly EntityQuery _query;
        private readonly ViewPool<UnitView> _pool;
        private readonly List<VisibleNpc> _visible = new List<VisibleNpc>();
        private readonly FacingRules _facing = default;
        private readonly ProfilerMarker _syncMarker = new ProfilerMarker("Pit.NpcViews.Sync");

        public NpcViews(World world, WatchedLocation watched, IsoProjection projection, UnitViewFactory factory, UnitStyler styler, UnitAnimator animator, PresentationConfig config, ViewDestroyer destroyer)
        {
            _watched = watched;
            _projection = projection;
            _factory = factory;
            _styler = styler;
            _animator = animator;
            _config = config;
            // Owned by the world and disposed with it.
            _query = world.EntityManager.CreateEntityQuery(
                ComponentType.ReadOnly<Npc>(),
                ComponentType.ReadOnly<LocalTransform>(),
                ComponentType.ReadOnly<LocationId>());
            _pool = new ViewPool<UnitView>(() => CreateView(factory), destroyer);
        }

        /// <summary>The watched location's NPCs; empty in the hub view. Walk it by index: a foreach over a read-only list allocates.</summary>
        public IReadOnlyList<VisibleNpc> Visible => _visible;

        /// <summary>Call after <see cref="WatchedLocation.Refresh"/> of the same frame.</summary>
        public void Sync(float now)
        {
            using var marker = _syncMarker.Auto();
            if (_watched.Changed)
            {
                Release();
                if (_watched.IsLocation)
                {
                    Place(now);
                }
            }

            for (int i = 0; i < _visible.Count; i++)
            {
                _animator.Animate(_visible[i].View, now);
            }
        }

        /// <summary>Destroys every view, drawn or pooled; the container calls it when the scope goes.</summary>
        public void Dispose()
        {
            _visible.Clear();
            _pool.Dispose();
        }

        private UnitView CreateView(UnitViewFactory factory)
        {
            var view = factory.Create();
            view.Root.name = "Npc";
            return view;
        }

        private void Release()
        {
            for (int i = 0; i < _visible.Count; i++)
            {
                // Whoever takes the view next starts ashore.
                _factory.ResetReaction(_visible[i].View);
                _pool.Release(_visible[i].View);
            }

            _visible.Clear();
        }

        private void Place(float now)
        {
            _query.SetSharedComponentFilter(new LocationId { Index = _watched.Index });
            using var entities = _query.ToEntityArray(Allocator.Temp);
            using var npcs = _query.ToComponentDataArray<Npc>(Allocator.Temp);
            using var transforms = _query.ToComponentDataArray<LocalTransform>(Allocator.Temp);
            var axes = _projection.Axes();
            for (int i = 0; i < entities.Length; i++)
            {
                var view = _pool.Get();
                _styler.StyleNpc(view, npcs[i].DefinitionId);
                var place = transforms[i].Position.xy - _watched.Origin;
                _factory.PlaceStill(view, place);
                _animator.Begin(view, entities[i].Index, _facing.From(axes.ToView(npcs[i].Faces), Facing.Right, 0f, _config.FacingDeadZone), now);
                _visible.Add(new VisibleNpc(entities[i], npcs[i].DefinitionId, place, view));
            }
        }
    }
}
