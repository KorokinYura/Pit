using System.Collections.Generic;
using UnityEngine;

namespace Pit.Authoring.ContentAssets
{
    /// <summary>A shop definition; its key is the asset name. It lists its goods explicitly; the UI groups them by rank.</summary>
    [CreateAssetMenu(menuName = "Pit/Content/Shop")]
    public sealed class ShopAsset : ScriptableObject
    {
        public List<ItemAsset> Items = new List<ItemAsset>();
    }
}
