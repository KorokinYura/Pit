using System.Collections.Generic;
using Pit.Sim.Content;
using Unity.Entities;
using UnityEngine;

namespace Pit.Authoring
{
    /// <summary>
    /// Lists the game's content assets; baking converts them into the ContentBlob and the ContentDatabase singleton.
    /// Locations are registered in the order they appear in this list. The content is checked against the economy of the
    /// SimConfigAuthoring on the same GameObject (the crystal item, its value and recipes that would make crystals).
    /// </summary>
    public sealed class ContentCatalogAuthoring : MonoBehaviour
    {
        public List<ScriptableObject> Assets = new List<ScriptableObject>();

        private sealed class Baker : Baker<ContentCatalogAuthoring>
        {
            public override void Bake(ContentCatalogAuthoring authoring)
            {
                foreach (var asset in authoring.Assets)
                {
                    DependsOn(asset);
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

                var definitions = new ContentAssetConverter().Convert(authoring.Assets);
                var blob = new ContentBlobBuilder().Build(definitions, economy);
                AddBlobAsset(ref blob, out _);
                AddComponent(GetEntity(TransformUsageFlags.None), new ContentDatabase { Blob = blob });
            }
        }
    }
}
