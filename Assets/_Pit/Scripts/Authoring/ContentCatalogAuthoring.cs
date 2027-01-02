using Pit.ContentAssets;
using Pit.Sim.Content;
using Unity.Entities;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pit.Authoring
{
    /// <summary>
    /// Bakes the game's content catalog into the ContentBlob and the ContentDatabase singleton. Locations are registered
    /// in the order they appear in the catalog. The content is checked against the SimConfigAuthoring on the same
    /// GameObject: its economy (the crystal item, its value and recipes that would make crystals) and its smallest search
    /// distance (no enemy reaches farther).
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
                    if (asset is not LocationAsset location)
                    {
                        continue;
                    }

                    foreach (var place in location.Npcs)
                    {
                        DependsOn(place.Npc);
                    }

                    if (location.Map != null)
                    {
                        // MapReader reads the map's four tilemaps and the layer of every tile painted on them, so the bake
                        // depends on each of them and on each tile asset as well as on the map. The zone entries' tiles
                        // come in with the location asset.
                        DependsOn(location.Map);
                        DependsOnTiles(location.Map.Ground);
                        DependsOnTiles(location.Map.Walls);
                        DependsOnTiles(location.Map.Decor);
                        DependsOnTiles(location.Map.Zones);
                    }
                }

                // The content is checked against the config next to it: the crystal item and its value, and enemy reach
                // against the smallest search distance, a charge that picks the farthest against the default one.
                var config = GetComponent<SimConfigAuthoring>();
                var economy = config != null ? config.CreateEconomyRules() : default;
                var decisions = config != null ? config.CreateDecisionRules() : default;
                if (config != null)
                {
                    DependsOn(config.Crystal);
                    DependsOn(config.StartLocation);
                    config.CheckStartLocation(authoring.Catalog);
                }
                else
                {
                    Debug.LogError("ContentCatalogAuthoring: put a SimConfigAuthoring on the same GameObject; without it the content is not checked against the economy (the crystal item and recipes that would make crystals).", authoring);
                }

                var definitions = new ContentAssetConverter(new MapReader()).Convert(authoring.Catalog.Assets);
                var blob = new ContentBlobBuilder().Build(definitions, economy, decisions);
                AddBlobAsset(ref blob, out _);
                AddComponent(GetEntity(TransformUsageFlags.None), new ContentDatabase { Blob = blob });
            }

            private void DependsOnTiles(Tilemap? tilemap)
            {
                DependsOn(tilemap);
                if (tilemap == null)
                {
                    return;
                }

                var tiles = new TileBase[tilemap.GetUsedTilesCount()];
                tilemap.GetUsedTilesNonAlloc(tiles);
                foreach (var tile in tiles)
                {
                    DependsOn(tile);
                }
            }
        }
    }
}
