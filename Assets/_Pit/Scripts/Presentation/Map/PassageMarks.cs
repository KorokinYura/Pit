using System;
using System.Collections.Generic;
using Pit.Sim.Locations;
using Unity.Collections;
using Unity.Entities;
using Unity.Profiling;
using Unity.Transforms;
using UnityEngine;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// Marks every passage (<see cref="Passage"/>) of the watched location whose target is open; a closed one is hidden, so
    /// nothing gives it away. A passage never moves and a location never closes in play, so the world is read only when the
    /// watched location or the number of open locations changed. Views come from a pool of its own. Reads the world only.
    /// </summary>
    public sealed class PassageMarks : IDisposable
    {
        private readonly WatchedLocation _watched;
        private readonly IsoProjection _projection;
        private readonly PresentationScene _scene;
        private readonly PresentationConfig _config;
        private readonly EntityQuery _query;
        private readonly EntityQuery _openedQuery;
        private readonly ViewPool<PassageMark> _pool;
        private readonly List<VisiblePassage> _visible = new List<VisiblePassage>();
        private readonly List<UnfoundPassage> _unfound = new List<UnfoundPassage>();
        private readonly ProfilerMarker _syncMarker = new ProfilerMarker("Pit.PassageMarks.Sync");
        private int _openCount;

        public PassageMarks(World world, WatchedLocation watched, IsoProjection projection, PresentationScene scene, PresentationConfig config, ViewDestroyer destroyer)
        {
            _watched = watched;
            _projection = projection;
            _scene = scene;
            _config = config;
            // Owned by the world and disposed with it.
            _query = world.EntityManager.CreateEntityQuery(
                ComponentType.ReadOnly<Passage>(),
                ComponentType.ReadOnly<LocalTransform>(),
                ComponentType.ReadOnly<LocationId>());
            _openedQuery = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<OpenedLocation>());
            _pool = new ViewPool<PassageMark>(Create, destroyer);
        }

        /// <summary>The watched location's open passages; empty in the hub view. Walk it by index: a foreach over a read-only list allocates.</summary>
        public IReadOnlyList<VisiblePassage> Visible => _visible;

        /// <summary>Its passages still to be found by walking, which get no mark; walk it by index too.</summary>
        public IReadOnlyList<UnfoundPassage> Unfound => _unfound;

        /// <summary>Call after <see cref="WatchedLocation.Refresh"/> of the same frame.</summary>
        public void Sync()
        {
            using var marker = _syncMarker.Auto();
            // Without the list (a world before its first tick) nothing is open.
            bool hasOpened = _openedQuery.TryGetSingletonBuffer<OpenedLocation>(out var opened, true);
            int openCount = hasOpened ? opened.Length : 0;
            if (!_watched.Changed && openCount == _openCount)
            {
                return;
            }

            _openCount = openCount;
            Release();
            if (_watched.IsLocation && hasOpened)
            {
                Place(new OpenedLocationLookup(opened));
            }
        }

        /// <summary>Destroys every mark, shown or pooled; the container calls it when the scope goes.</summary>
        public void Dispose()
        {
            _visible.Clear();
            _unfound.Clear();
            _pool.Dispose();
        }

        /// <summary>A mark on the overlay layer: seen over the walls a door is in and over who stands at it.</summary>
        private PassageMark Create()
        {
            var root = new GameObject("Passage");
            root.transform.SetParent(_scene.ViewRoot, false);
            var renderer = root.AddComponent<SpriteRenderer>();
            renderer.sprite = _config.PassageMarkSprite;
            renderer.sortingLayerName = _config.OverlayLayer;
            renderer.sortingOrder = _config.PassageMarkOrder;
            return new PassageMark(root, renderer);
        }

        private void Release()
        {
            for (int i = 0; i < _visible.Count; i++)
            {
                _pool.Release(_visible[i].View);
            }

            _visible.Clear();
            _unfound.Clear();
        }

        private void Place(in OpenedLocationLookup opened)
        {
            _query.SetSharedComponentFilter(new LocationId { Index = _watched.Index });
            using var entities = _query.ToEntityArray(Allocator.Temp);
            using var passages = _query.ToComponentDataArray<Passage>(Allocator.Temp);
            using var transforms = _query.ToComponentDataArray<LocalTransform>(Allocator.Temp);
            for (int i = 0; i < entities.Length; i++)
            {
                var place = transforms[i].Position.xy - _watched.Origin;
                if (!opened.IsOpen(passages[i].Target))
                {
                    if (passages[i].IsFoundByWalking)
                    {
                        _unfound.Add(new UnfoundPassage(place, passages[i].Area));
                    }

                    continue;
                }

                var view = _pool.Get();
                view.Root.transform.localPosition = _projection.ToView(place);
                _visible.Add(new VisiblePassage(entities[i], passages[i].Target, place, passages[i].Area, view));
            }
        }
    }
}
