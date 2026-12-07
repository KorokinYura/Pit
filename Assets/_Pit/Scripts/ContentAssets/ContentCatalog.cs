using System.Collections.Generic;
using UnityEngine;

namespace Pit.ContentAssets
{
    /// <summary>
    /// The game's one list of content assets. The simulation subscene bakes it into the content blob (locations register
    /// in list order); presentation reads looks and maps from it through its index.
    /// </summary>
    [CreateAssetMenu(menuName = "Pit/Content/Catalog")]
    public sealed class ContentCatalog : ScriptableObject
    {
        public List<ScriptableObject> Assets = new List<ScriptableObject>();
    }
}
