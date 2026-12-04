using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pit.Presentation
{
    /// <summary>
    /// The scene objects presentation draws into. References only: the presentation classes get it injected and do the work.
    /// </summary>
    public sealed class PresentationScene : MonoBehaviour
    {
        [Tooltip("Isometric grid; one cell is one simulation tile.")]
        public Grid Grid = null!;
        public Tilemap FloorTilemap = null!;
        public Tilemap WallTilemap = null!;
        [Tooltip("Parent of unit and loot views; positions are in its space.")]
        public Transform ViewRoot = null!;
        public Transform CameraTarget = null!;
        public Camera Camera = null!;
    }
}
