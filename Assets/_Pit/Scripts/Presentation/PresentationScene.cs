using Unity.Cinemachine;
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
        [Tooltip("World-space point the follow camera tracks; presentation moves it to the selected character's view.")]
        public Transform CameraTarget = null!;
        [Tooltip("The main camera, driven by a CinemachineBrain.")]
        public Camera Camera = null!;
        [Tooltip("Orthographic Cinemachine camera that follows CameraTarget; its lens size is the zoom.")]
        public CinemachineCamera FollowCamera = null!;
    }
}
