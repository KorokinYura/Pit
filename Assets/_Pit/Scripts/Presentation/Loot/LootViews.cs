using System;
using Pit.Presentation.Map;
using Pit.Sim.Content;
using Pit.Sim.Locations;
using Pit.Sim.Loot;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;

namespace Pit.Presentation.Loot
{
    /// <summary>
    /// Draws the ground items of the watched location as pooled sprites tinted by rarity. Ground items don't move, so a
    /// view is placed and tinted once, when it appears, and a frame with the same watched location and no ground item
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
        private readonly PresentationConfig _config;
        private readonly EntityQuery _query;
        private readonly EntityQuery _contentQuery;
        private readonly EntityViewSet<LootView> _views;
        private int _drawnIndex = NotDrawn;
        private int _drawnVersion;

        public LootViews(World world, WatchedLocation watched, IsoProjection projection, LootViewFactory factory, PresentationConfig config, ViewDestroyer destroyer)
        {
            var entityManager = world.EntityManager;
            _entityManager = entityManager;
            _watched = watched;
            _projection = projection;
            _config = config;
            // Owned by the world and disposed with it.
            _query = entityManager.CreateEntityQuery(
                ComponentType.ReadOnly<GroundItem>(),
                ComponentType.ReadOnly<LocalTransform>(),
                ComponentType.ReadOnly<LocationId>());
            _contentQuery = entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            _views = new EntityViewSet<LootView>(_query, factory.Create, destroyer);
        }

        /// <summary>
        /// Call after <see cref="WatchedLocation.Refresh"/> of the same frame. Without the content singleton (a SubScene
        /// reloading for a frame) the views of a still-watched location stay as they are, and new loot waits for it.
        /// Walks the items only when the watched location or the set of ground items (the GroundItem order version: any
        /// item created or destroyed, in any location) changed since the last walk.
        /// </summary>
        public void Sync()
        {
            bool hasContent = _contentQuery.TryGetSingleton<ContentDatabase>(out var content);
            if (!hasContent && _watched.IsLocation)
            {
                return;
            }

            int watchedIndex = _watched.IsLocation ? _watched.Index : NoLocation;
            int version = _entityManager.GetComponentOrderVersion<GroundItem>();
            if (watchedIndex == _drawnIndex && version == _drawnVersion)
            {
                return;
            }

            _views.BeginFrame();
            if (_watched.IsLocation)
            {
                Draw(content.Blob);
            }

            _views.EndFrame();
            _drawnIndex = watchedIndex;
            _drawnVersion = version;
        }

        /// <summary>Destroys every loot view; the container calls it when the scope goes.</summary>
        public void Dispose()
        {
            _views.Dispose();
        }

        private void Draw(BlobAssetReference<ContentBlob> content)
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
                    view.Icon.color = GetRarityColor(ref content.Value, items[i].ItemId);
                    view.Root.transform.localPosition = _projection.ToView(transforms[i].Position.xy - _watched.Origin);
                }
            }
        }

        /// <summary>The tint of an item's rarity; an item missing from content takes the first color.</summary>
        private Color GetRarityColor(ref ContentBlob content, ContentId itemId)
        {
            int itemIndex = content.FindItem(itemId);
            if (itemIndex < 0)
            {
                return _config.RarityColors[0];
            }

            int colorIndex = (int)content.Items[itemIndex].Rarity / 10;
            return _config.RarityColors[math.clamp(colorIndex, 0, _config.RarityColors.Length - 1)];
        }
    }
}
