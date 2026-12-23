using Pit.Authoring;
using Pit.ContentAssets;
using Pit.Sim.Content;
using UnityEditor;

namespace Pit.Tests.Support
{
    /// <summary>The game's shipped content: the one catalog that Main.unity and the simulation subscene use.</summary>
    public sealed class ShippedContent
    {
        public const string CatalogPath = "Assets/_Pit/Content/ContentCatalog.asset";

        /// <summary>The shipped catalog; an asset, so nothing to destroy.</summary>
        public ContentCatalog LoadCatalog()
        {
            return AssetDatabase.LoadAssetAtPath<ContentCatalog>(CatalogPath);
        }

        /// <summary>Everything the game ships, as the simulation reads it.</summary>
        public ContentDefinitions Create()
        {
            return new ContentAssetConverter(new MapReader()).Convert(LoadCatalog().Assets);
        }
    }
}
