using System.Collections.Generic;
using UnityEngine;

namespace Pit.ContentAssets
{
    /// <summary>The works of others in the game, listed in the main menu. Presentation only: not in the catalog, never baked.</summary>
    [CreateAssetMenu(menuName = "Pit/Content/Credits")]
    public sealed class CreditsAsset : ScriptableObject
    {
        [Tooltip("Listed in this order.")]
        public List<CreditEntry> Rows = new List<CreditEntry>();
    }
}
