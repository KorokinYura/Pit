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
    }
}
