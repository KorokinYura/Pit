using System;
using System.Collections.Generic;
using Pit.Sim.Locations;
using Unity.Entities;
using UnityEngine;
using UnityEngine.Pool;
using Object = UnityEngine.Object;

namespace Pit.Presentation
{
    /// <summary>
    /// The pooled views of the entities one read-only query matches in the watched location. Per frame:
    /// <see cref="BeginFrame"/>, <see cref="SelectLocation"/>, <see cref="Get"/> for every entity the query returns,
    /// <see cref="EndFrame"/>. A view is created when its entity first appears and released when it is not asked for in a
    /// frame (gone, or the watched location changed); views are keyed by the whole <see cref="Entity"/>, so a reused
    /// entity index is a new view, and a released entity is never read again. <see cref="Dispose"/> destroys every view,
    /// drawn or pooled.
    /// </summary>
    public sealed class EntityViewSet<TView> : IDisposable where TView : class, IView
    {
        private readonly EntityQuery _query;
        private readonly ObjectPool<TView> _pool;
        private readonly Dictionary<Entity, TView> _views = new Dictionary<Entity, TView>();
        private readonly HashSet<Entity> _present = new HashSet<Entity>();
        private readonly List<Entity> _gone = new List<Entity>();
        private int _filteredIndex = -1;

        /// <param name="query">Filtered by <see cref="LocationId"/> through <see cref="SelectLocation"/>.</param>
        public EntityViewSet(EntityQuery query, Func<TView> create)
        {
            _query = query;
            _pool = new ObjectPool<TView>(create, view => view.Root.SetActive(true), view => view.Root.SetActive(false), Destroy);
        }

        public void BeginFrame()
        {
            _present.Clear();
        }

        /// <summary>
        /// Points the query at a location. When it differs from the last one every view goes, even of an entity that is in
        /// both: its views hold positions local to the old origin.
        /// </summary>
        public void SelectLocation(int locationIndex)
        {
            if (_filteredIndex == locationIndex)
            {
                return;
            }

            ReleaseAll();
            _query.SetSharedComponentFilter(new LocationId { Index = locationIndex });
            _filteredIndex = locationIndex;
        }

        /// <summary>The entity's view, marked as drawn this frame; a new one (<paramref name="isNew"/>) comes from the pool.</summary>
        public TView Get(Entity entity, out bool isNew)
        {
            _present.Add(entity);
            isNew = !_views.TryGetValue(entity, out var view);
            if (isNew)
            {
                view = _pool.Get();
                _views.Add(entity, view);
            }

            return view;
        }

        public bool TryGet(Entity entity, out TView view)
        {
            return _views.TryGetValue(entity, out view);
        }

        /// <summary>Returns the views of entities not drawn this frame to the pool.</summary>
        public void EndFrame()
        {
            ReleaseGone();
        }

        /// <summary>Destroys the drawn views and the pooled ones.</summary>
        public void Dispose()
        {
            foreach (var view in _views.Values)
            {
                Destroy(view);
            }

            _views.Clear();
            _pool.Dispose();
        }

        /// <summary>
        /// Destroys a view's object unless it went with its scene already (leaving play mode destroys the scene before the
        /// container disposes the views). Outside play mode Object.Destroy only logs an error, so it destroys at once
        /// there: with domain reload off, Unity clears every live pool when it is back in edit mode.
        /// </summary>
        private void Destroy(TView view)
        {
            var root = view.Root;
            if (root == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Object.Destroy(root);
            }
            else
            {
                Object.DestroyImmediate(root);
            }
        }

        private void ReleaseAll()
        {
            foreach (var view in _views.Values)
            {
                _pool.Release(view);
            }

            _views.Clear();
        }

        private void ReleaseGone()
        {
            _gone.Clear();
            foreach (var entity in _views.Keys)
            {
                if (!_present.Contains(entity))
                {
                    _gone.Add(entity);
                }
            }

            foreach (var entity in _gone)
            {
                _pool.Release(_views[entity]);
                _views.Remove(entity);
            }
        }
    }
}
