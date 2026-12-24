using System;
using System.Collections.Generic;
using Pit.Sim.Locations;
using Unity.Entities;

namespace Pit.Presentation
{
    /// <summary>
    /// The pooled views of the entities one read-only query matches in the watched location. Per frame:
    /// <see cref="BeginFrame"/>, <see cref="SelectLocation"/>, <see cref="Get"/> for every entity the query returns,
    /// <see cref="EndFrame"/>. A view can outlive its entity's membership (a corpse): <see cref="TryTake"/>, then
    /// <see cref="Release"/>. A view is created when its entity first appears and released when it is not asked for in a
    /// frame (gone, or the watched location changed); views are keyed by the whole <see cref="Entity"/>, so a reused
    /// entity index is a new view, and a released entity is never read again. A view the set releases itself is first
    /// restored (when the set was given a restore), so the pool keeps it whole. <see cref="Dispose"/> destroys every view,
    /// drawn or pooled (through its <see cref="ViewPool{TView}"/>).
    /// </summary>
    public sealed class EntityViewSet<TView> : IDisposable where TView : class, IView
    {
        private readonly EntityQuery _query;
        private readonly ViewPool<TView> _pool;
        private readonly Action<TView>? _restore;
        private readonly Dictionary<Entity, TView> _views = new Dictionary<Entity, TView>();
        private readonly HashSet<Entity> _present = new HashSet<Entity>();
        private readonly List<Entity> _gone = new List<Entity>();
        private int _filteredIndex = -1;

        /// <param name="query">Filtered by <see cref="LocationId"/> through <see cref="SelectLocation"/>.</param>
        /// <param name="restore">
        /// Undoes what was changed on a view (a unit's flash and recoil, a body's hidden shadow, its gear), called before the
        /// set releases a view of an entity gone or of the old location; a view handed to <see cref="Release"/> is restored by its caller.
        /// </param>
        public EntityViewSet(EntityQuery query, Func<TView> create, ViewDestroyer destroyer, Action<TView>? restore = null)
        {
            _query = query;
            _pool = new ViewPool<TView>(create, destroyer);
            _restore = restore;
        }

        /// <summary>The views keyed by an entity now.</summary>
        public int Count => _views.Count;

        /// <summary>The entities with their views, for a foreach that allocates nothing.</summary>
        public Dictionary<Entity, TView>.Enumerator GetEnumerator()
        {
            return _views.GetEnumerator();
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

        /// <summary>
        /// Takes an entity's view out of the set without releasing it: it stays shown and taken, no longer keyed by the
        /// entity, until the caller hands it to <see cref="Release"/> (or <see cref="Dispose"/> destroys it).
        /// </summary>
        public bool TryTake(Entity entity, out TView view)
        {
            return _views.Remove(entity, out view);
        }

        /// <summary>Returns a view taken out with <see cref="TryTake"/> to the pool.</summary>
        public void Release(TView view)
        {
            _pool.Release(view);
        }

        /// <summary>Returns the views of entities not drawn this frame to the pool.</summary>
        public void EndFrame()
        {
            ReleaseGone();
        }

        /// <summary>Destroys the drawn views and the pooled ones.</summary>
        public void Dispose()
        {
            _views.Clear();
            _pool.Dispose();
        }

        private void ReleaseAll()
        {
            foreach (var view in _views.Values)
            {
                _restore?.Invoke(view);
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
                var view = _views[entity];
                _restore?.Invoke(view);
                _pool.Release(view);
                _views.Remove(entity);
            }
        }
    }
}
