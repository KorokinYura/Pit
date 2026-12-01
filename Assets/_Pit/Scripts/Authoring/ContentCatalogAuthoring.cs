using System.Collections.Generic;
using Pit.Sim.Content;
using Unity.Entities;
using UnityEngine;

namespace Pit.Authoring
{
    /// <summary>
    /// Lists the game's content assets; baking converts them into the ContentBlob and the ContentDatabase singleton.
    /// Locations are registered in the order they appear in this list.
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

                var definitions = new ContentAssetConverter().Convert(authoring.Assets);
                var blob = new ContentBlobBuilder().Build(definitions);
                AddBlobAsset(ref blob, out _);
                AddComponent(GetEntity(TransformUsageFlags.None), new ContentDatabase { Blob = blob });
            }
        }
    }
}
