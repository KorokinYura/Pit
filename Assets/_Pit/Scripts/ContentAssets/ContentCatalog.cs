using System.Collections.Generic;
using UnityEngine;

namespace Pit.ContentAssets
{
    /// <summary>
    /// The game's one list of content assets. The simulation subscene bakes it into the content blob (locations register
    /// in list order); presentation reads looks, maps and interface texts and icons from it
    /// through its index.
    /// </summary>
    [CreateAssetMenu(menuName = "Pit/Content/Catalog")]
    public sealed class ContentCatalog : ScriptableObject
    {
        public List<ScriptableObject> Assets = new List<ScriptableObject>();
    }
}
