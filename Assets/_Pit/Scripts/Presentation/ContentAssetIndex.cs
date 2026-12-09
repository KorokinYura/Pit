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
    /// content blob. Built once from the game's one catalog; each kind has its own lookup. The one appearance asset's
    /// hairstyles, beards and skin tones are found by the ContentId of their keys.
    /// </summary>
    public sealed class ContentAssetIndex
    {
        private readonly Dictionary<ContentId, ClassAsset> _classes = new Dictionary<ContentId, ClassAsset>();
        private readonly Dictionary<ContentId, EnemyAsset> _enemies = new Dictionary<ContentId, EnemyAsset>();
        private readonly Dictionary<ContentId, ItemAsset> _items = new Dictionary<ContentId, ItemAsset>();
        private readonly Dictionary<ContentId, LocationAsset> _locations = new Dictionary<ContentId, LocationAsset>();
        private readonly Dictionary<ContentId, AppearanceOption> _hairstyles = new Dictionary<ContentId, AppearanceOption>();
        private readonly Dictionary<ContentId, AppearanceOption> _beards = new Dictionary<ContentId, AppearanceOption>();
        private readonly Dictionary<ContentId, SkinTone> _skinTones = new Dictionary<ContentId, SkinTone>();

        /// <summary>
        /// Throws on an empty catalog entry, on two assets of one kind with the same id, on a second appearance asset and
        /// on two options of one kind with the same id.
        /// </summary>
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
                    case AppearanceAsset appearance:
                        AddAppearance(appearance);
                        break;
                }
            }
        }

        /// <summary>The catalog's appearance asset; null for content without one (its characters draw their class look).</summary>
        public AppearanceAsset? Appearance { get; private set; }

        public bool TryGetClass(ContentId id, [MaybeNullWhen(false)] out ClassAsset asset) => _classes.TryGetValue(id, out asset);

        public bool TryGetEnemy(ContentId id, [MaybeNullWhen(false)] out EnemyAsset asset) => _enemies.TryGetValue(id, out asset);

        public bool TryGetItem(ContentId id, [MaybeNullWhen(false)] out ItemAsset asset) => _items.TryGetValue(id, out asset);

        public bool TryGetLocation(ContentId id, [MaybeNullWhen(false)] out LocationAsset asset) => _locations.TryGetValue(id, out asset);

        public bool TryGetHairstyle(ContentId id, [MaybeNullWhen(false)] out AppearanceOption option) => _hairstyles.TryGetValue(id, out option);

        public bool TryGetBeard(ContentId id, [MaybeNullWhen(false)] out AppearanceOption option) => _beards.TryGetValue(id, out option);

        public bool TryGetSkinTone(ContentId id, [MaybeNullWhen(false)] out SkinTone tone) => _skinTones.TryGetValue(id, out tone);

        private void AddAppearance(AppearanceAsset appearance)
        {
            if (Appearance != null)
            {
                throw new ArgumentException($"Content catalog: '{appearance.name}' is a second appearance asset; the catalog lists one ('{Appearance.name}').");
            }

            Appearance = appearance;
            AddKeyed(_hairstyles, appearance.Hairstyles, option => option.Key, "hairstyle");
            AddKeyed(_beards, appearance.Beards, option => option.Key, "beard");
            AddKeyed(_skinTones, appearance.SkinTones, tone => tone.Key, "skin tone");
        }

        /// <summary>Each entry by the id of its key; throws on two entries of one kind with the same id.</summary>
        private void AddKeyed<T>(Dictionary<ContentId, T> entries, List<T> listed, Func<T, string> keyOf, string kind)
        {
            foreach (var entry in listed)
            {
                string key = keyOf(entry);
                if (!entries.TryAdd(new ContentId(key), entry))
                {
                    throw new ArgumentException($"Content catalog: {kind} '{key}' has the id of another {kind}.");
                }
            }
        }

        private void Add<T>(Dictionary<ContentId, T> assets, T asset, string kind) where T : ScriptableObject
        {
            if (!assets.TryAdd(new ContentId(asset.name), asset))
            {
                throw new ArgumentException($"Content catalog: '{asset.name}' has the id of another {kind}.");
            }
        }
    }
}
