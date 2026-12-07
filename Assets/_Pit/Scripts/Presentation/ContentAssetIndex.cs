using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Pit.ContentAssets;
using Pit.Sim.Content;
using UnityEngine;

namespace Pit.Presentation
{
    /// <summary>
    /// Finds the content asset behind a ContentId (its key is the asset's name), for looks and maps only: rules read the
    /// content blob. Built once from the game's one catalog; each kind has its own lookup.
    /// </summary>
    public sealed class ContentAssetIndex
    {
        private readonly Dictionary<ContentId, ClassAsset> _classes = new Dictionary<ContentId, ClassAsset>();
        private readonly Dictionary<ContentId, EnemyAsset> _enemies = new Dictionary<ContentId, EnemyAsset>();
        private readonly Dictionary<ContentId, ItemAsset> _items = new Dictionary<ContentId, ItemAsset>();
        private readonly Dictionary<ContentId, LocationAsset> _locations = new Dictionary<ContentId, LocationAsset>();

        /// <summary>Throws on an empty catalog entry and on two assets of one kind with the same id.</summary>
        public ContentAssetIndex(ContentCatalog catalog)
        {
            for (int i = 0; i < catalog.Assets.Count; i++)
            {
                var asset = catalog.Assets[i];
                // Unity's null check: it also catches a reference to a deleted asset.
                if (asset == null)
                {
                    throw new ArgumentException($"Content catalog entry {i} is empty.", nameof(catalog));
                }

                switch (asset)
                {
                    case ClassAsset characterClass:
                        Add(_classes, characterClass, "class");
                        break;
                    case EnemyAsset enemy:
                        Add(_enemies, enemy, "enemy");
                        break;
                    case ItemAsset item:
                        Add(_items, item, "item");
                        break;
                    case LocationAsset location:
                        Add(_locations, location, "location");
                        break;
                }
            }
        }

        public bool TryGetClass(ContentId id, [MaybeNullWhen(false)] out ClassAsset asset) => _classes.TryGetValue(id, out asset);

        public bool TryGetEnemy(ContentId id, [MaybeNullWhen(false)] out EnemyAsset asset) => _enemies.TryGetValue(id, out asset);

        public bool TryGetItem(ContentId id, [MaybeNullWhen(false)] out ItemAsset asset) => _items.TryGetValue(id, out asset);

        public bool TryGetLocation(ContentId id, [MaybeNullWhen(false)] out LocationAsset asset) => _locations.TryGetValue(id, out asset);

        private void Add<T>(Dictionary<ContentId, T> assets, T asset, string kind) where T : ScriptableObject
        {
            if (!assets.TryAdd(new ContentId(asset.name), asset))
            {
                throw new ArgumentException($"Content catalog: '{asset.name}' has the id of another {kind}.");
            }
        }
    }
}
