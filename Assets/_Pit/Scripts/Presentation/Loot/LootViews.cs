using System;
using System.Collections.Generic;
using Pit.Presentation.Map;
using Pit.Sim.Locations;
using Pit.Sim.Loot;
using Unity.Collections;
using Unity.Entities;
using Unity.Transforms;
using UnityEngine;

namespace Pit.Presentation.Loot
{
    /// <summary>
    /// Draws each ground item of the watched location as its own icon, from the pool. Ground items don't move, so a view is
    /// placed and given its icon once, when it appears, and a frame with the same watched location and no ground item
    /// created or destroyed since the last walk has nothing to draw. Reads the world only through read-only queries.
    /// </summary>
    public sealed class LootViews : IDisposable
    {
        // The watched index of the hub view (as WatchedLocation.Index), and the last walk's one before the first walk.
        private const int NoLocation = -1;
        private const int NotDrawn = int.MinValue;

        private readonly EntityManager _entityManager;
        private readonly WatchedLocation _watched;
        private readonly IsoProjection _projection;
        private readonly LootViewFactory _factory;
        private readonly ContentAssetIndex _assets;
        private readonly EntityQuery _query;
        private readonly EntityViewSet<LootView> _views;
        private int _drawnIndex = NotDrawn;
        private int _drawnVersion;

        public LootViews(World world, WatchedLocation watched, IsoProjection projection, LootViewFactory factory, ContentAssetIndex assets, ViewDestroyer destroyer)
        {
            var entityManager = world.EntityManager;
            _entityManager = entityManager;
            _watched = watched;
            _projection = projection;
            _factory = factory;
            _assets = assets;
            // Owned by the world and disposed with it.
            _query = entityManager.CreateEntityQuery(
                ComponentType.ReadOnly<GroundItem>(),
                ComponentType.ReadOnly<LocalTransform>(),
                ComponentType.ReadOnly<LocationId>());
            _views = new EntityViewSet<LootView>(_query, factory.Create, destroyer);
        }

        /// <summary>
        /// Call after <see cref="WatchedLocation.Refresh"/> of the same frame.
        /// Walks the items only when the watched location or the set of ground items (the GroundItem order version: any
        /// item created or destroyed, in any location) changed since the last walk.
        /// </summary>
        public void Sync()
        {
            int watchedIndex = _watched.IsLocation ? _watched.Index : NoLocation;
            int version = _entityManager.GetComponentOrderVersion<GroundItem>();
            if (watchedIndex == _drawnIndex && version == _drawnVersion)
            {
                return;
            }

            _views.BeginFrame();
            if (_watched.IsLocation)
            {
                Draw();
            }

            _views.EndFrame();
            _drawnIndex = watchedIndex;
            _drawnVersion = version;
        }

        /// <summary>The drawn items with their views, for a foreach that allocates nothing.</summary>
        public Dictionary<Entity, LootView>.Enumerator GetEnumerator()
        {
            return _views.GetEnumerator();
        }

        /// <summary>What an item's drawn icon covers, in the view root's space; none for an item not drawn as of the last <see cref="Sync"/>.</summary>
        public bool TryGetIconRect(Entity item, out Rect rect)
        {
            bool isDrawn = _views.TryGet(item, out var view);
            rect = isDrawn ? view.IconRect : default;
            return isDrawn;
        }

        /// <summary>Destroys every loot view; the container calls it when the scope goes.</summary>
        public void Dispose()
        {
            _views.Dispose();
        }

        private void Draw()
        {
            _views.SelectLocation(_watched.Index);

            using var entities = _query.ToEntityArray(Allocator.Temp);
            using var items = _query.ToComponentDataArray<GroundItem>(Allocator.Temp);
            using var transforms = _query.ToComponentDataArray<LocalTransform>(Allocator.Temp);
            for (int i = 0; i < entities.Length; i++)
            {
                var view = _views.Get(entities[i], out bool isNew);
                if (isNew)
                {
                    _factory.Apply(view, _assets.ItemIcon(items[i].ItemId));
                    var place = _projection.ToView(transforms[i].Position.xy - _watched.Origin);
                    view.Root.transform.localPosition = place;
                    view.IconRect = RectOf(view.Icon, place);
                }
            }
        }

        private Rect RectOf(SpriteRenderer icon, Vector3 place)
        {
            var bounds = icon.sprite.bounds;
            var scale = icon.transform.localScale;
            var size = Vector2.Scale(bounds.size, scale);
            return new Rect((Vector2)(place + Vector3.Scale(bounds.center, scale)) - size * 0.5f, size);
        }
    }
}
