using Pit.ContentAssets;
using Pit.Sim.Content;
using Unity.Entities;
using UnityEngine;

namespace Pit.Authoring
{
    /// <summary>
    /// Bakes the game's content catalog into the ContentBlob and the ContentDatabase singleton. Locations are registered
    /// in the order they appear in the catalog. The content is checked against the economy of the SimConfigAuthoring on
    /// the same GameObject (the crystal item, its value and recipes that would make crystals).
    /// </summary>
    public sealed class ContentCatalogAuthoring : MonoBehaviour
    {
        public ContentCatalog? Catalog;

        private sealed class Baker : Baker<ContentCatalogAuthoring>
        {
            public override void Bake(ContentCatalogAuthoring authoring)
            {
                if (authoring.Catalog == null)
                {
                    Debug.LogError("ContentCatalogAuthoring: set its Catalog (Assets/_Pit/Content/ContentCatalog.asset); without it no content is baked.", authoring);
                    return;
                }

                DependsOn(authoring.Catalog);
                foreach (var asset in authoring.Catalog.Assets)
                {
                    DependsOn(asset);
                    if (asset is LocationAsset location && location.Map != null)
                    {
                        // MapReader reads the map's Ground and Walls tilemaps, so the bake depends on them as well as on the map.
                        DependsOn(location.Map);
                        DependsOn(location.Map.Ground);
                        DependsOn(location.Map.Walls);
                    }
                }

                // The content is checked against the economy config next to it: the crystal item and its value.
                var config = GetComponent<SimConfigAuthoring>();
                var economy = config != null ? config.CreateEconomyRules() : default;
                if (config != null)
                {
                    DependsOn(config.Crystal);
                }
                else
                {
                    Debug.LogError("ContentCatalogAuthoring: put a SimConfigAuthoring on the same GameObject; without it the content is not checked against the economy (the crystal item and recipes that would make crystals).", authoring);
                }

                var definitions = new ContentAssetConverter(new MapReader()).Convert(authoring.Catalog.Assets);
                var blob = new ContentBlobBuilder().Build(definitions, economy);
                AddBlobAsset(ref blob, out _);
                AddComponent(GetEntity(TransformUsageFlags.None), new ContentDatabase { Blob = blob });
            }
        }
    }
}
