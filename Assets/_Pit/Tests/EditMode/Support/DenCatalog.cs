using System;
using Pit.ContentAssets;
using Pit.Sim.Content;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Pit.Tests.Support
{
    /// <summary>The shipped catalog with the boss location of <see cref="TestContent.CreateWithDen"/>, "Old den", and its key, the "Wolf lure".</summary>
    public sealed class DenCatalog : IDisposable
    {
        private readonly ItemAsset _key;
        private readonly LocationAsset _den;

        public DenCatalog()
        {
            var shipped = new ShippedContent().LoadCatalog().Assets;
            _key = Create<ItemAsset>(TestContent.DenKey);
            _key.DisplayName = "Wolf lure";
            _key.Kind = ItemKind.BossKey;
            _den = Create<LocationAsset>(TestContent.Den);
            _den.DisplayName = "Old den";
            _den.KeyItem = _key;
            Catalog = Create<ContentCatalog>("catalog");
            Catalog.Assets.AddRange(shipped);
            Catalog.Assets.Add(_key);
            Catalog.Assets.Add(_den);
        }

        public ContentCatalog Catalog { get; }

        public void Dispose()
        {
            Object.DestroyImmediate(Catalog);
            Object.DestroyImmediate(_den);
            Object.DestroyImmediate(_key);
        }

        private T Create<T>(string key)
            where T : ScriptableObject
        {
            var asset = ScriptableObject.CreateInstance<T>();
            asset.name = key;
            return asset;
        }
    }
}
