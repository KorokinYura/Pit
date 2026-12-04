using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pit.Presentation
{
    /// <summary>Every look-and-feel value of the presentation: sprites, tiles, colors, sizes and sorting layers.</summary>
    [CreateAssetMenu(menuName = "Pit/Presentation Config")]
    public sealed class PresentationConfig : ScriptableObject
    {
        [Header("Map")]
        [Tooltip("Drawn on every walkable cell of the watched location.")]
        public TileBase FloorTile = null!;
        [Tooltip("Drawn on every blocked cell of the watched location.")]
        public TileBase WallTile = null!;
    }
}
