using System;
using System.Collections.Generic;
using UnityEngine.Pool;

namespace Pit.Presentation
{
    /// <summary>
    /// A pool of views: <see cref="Get"/> shows a view (a new one or a pooled one), <see cref="Release"/> hides it and keeps
    /// it for later. <see cref="Dispose"/> destroys every view it created, taken or pooled, through the
    /// <see cref="ViewDestroyer"/>: every pool of view objects goes through it. Each view is destroyed once: the taken
    /// ones here, the pooled ones (and any the pool drops past its size) by the pool.
    /// </summary>
    public sealed class ViewPool<TView> : IDisposable where TView : class, IView
    {
        private readonly ObjectPool<TView> _pool;
        private readonly HashSet<TView> _taken = new HashSet<TView>();
        private readonly ViewDestroyer _destroyer;

        public ViewPool(Func<TView> create, ViewDestroyer destroyer)
        {
            _destroyer = destroyer;
            // Taken views are tracked in _taken, which is the double-release check; the pool's own one would only slow
            // every release down in the editor.
            _pool = new ObjectPool<TView>(create, view => view.Root.SetActive(true), view => view.Root.SetActive(false), Destroy, collectionCheck: false);
        }

        public TView Get()
        {
            var view = _pool.Get();
            _taken.Add(view);
            return view;
        }

        /// <summary>Hides a taken view and keeps it. A view not taken from this pool, or released already, is a bug.</summary>
        public void Release(TView view)
        {
            if (!_taken.Remove(view))
            {
                throw new InvalidOperationException("The view was not taken from this pool, or was released already.");
            }

            _pool.Release(view);
        }

        /// <summary>Destroys the views taken and the pooled ones.</summary>
        public void Dispose()
        {
            foreach (var view in _taken)
            {
                Destroy(view);
            }

            _taken.Clear();
            // Destroys the pooled views.
            _pool.Dispose();
        }

        private void Destroy(TView view)
        {
            _destroyer.Destroy(view.Root);
        }
    }
}
