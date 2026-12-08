using Pit.Presentation;
using UnityEditor;

namespace Pit.Tests.Support
{
    /// <summary>The game's shipped presentation config, the one Main.unity draws with.</summary>
    public sealed class ShippedPresentation
    {
        public const string ConfigPath = "Assets/_Pit/Presentation/PresentationConfig.asset";

        /// <summary>The shipped config; an asset, so nothing to destroy.</summary>
        public PresentationConfig LoadConfig()
        {
            return AssetDatabase.LoadAssetAtPath<PresentationConfig>(ConfigPath);
        }
    }
}
