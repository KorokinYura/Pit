using System.Collections.Generic;
using UnityEngine;

namespace Pit.ContentAssets
{
    /// <summary>
    /// Somebody who stands in a location without being a unit; its key is the asset name. Placed by the location's
    /// <see cref="LocationAsset.Npcs"/>, not listed in the catalog. Read by presentation only: the bake takes its key.
    /// </summary>
    [CreateAssetMenu(menuName = "Pit/Content/NPC")]
    public sealed class NpcAsset : ScriptableObject
    {
        [Tooltip("What the interface calls it.")]
        public string DisplayName = "";
        [Tooltip("How it is drawn. It only stands, so Idle, Frame, Tint and ShadowWidth are all it needs.")]
        public BodyLook Look = new BodyLook();
        [TextArea]
        [Tooltip("What it says now and then to a character of the watched group who comes near, over its head; empty: nothing.")]
        public List<string> Remarks = new List<string>();
        [Tooltip("It speaks to everyone who comes near, not only by chance; its silence between two remarks stays.")]
        public bool AlwaysRemarks;
        [Tooltip("The location whose way it bars, the target of a passage beside it: once that is open it says nothing more. Empty: it bars none.")]
        public LocationAsset? Bars;
    }
}
