using Unity.Cinemachine;
using UnityEngine;

namespace Pit.Presentation
{
    /// <summary>
    /// The scene objects presentation draws into. References only: the presentation classes get it injected and do the work.
    /// </summary>
    public sealed class PresentationScene : MonoBehaviour
    {
        [Tooltip("Isometric grid; one cell is one simulation tile.")]
        public Grid Grid = null!;
        [Tooltip("Parent of the watched location's map, a child of Grid at its origin: the drawn map's cells are the grid's.")]
        public Transform MapRoot = null!;
        [Tooltip("Parent of unit and loot views; positions are in its space.")]
        public Transform ViewRoot = null!;
        [Tooltip("World-space point the follow camera tracks; presentation moves it to the selected character's view.")]
        public Transform CameraTarget = null!;
        [Tooltip("The main camera, driven by a CinemachineBrain.")]
        public Camera Camera = null!;
        [Tooltip("Orthographic Cinemachine camera that follows CameraTarget; its lens size is the zoom.")]
        public CinemachineCamera FollowCamera = null!;
        [Tooltip("The follow camera's offset on the screen, applied after everything that places it (Apply After: Noise) and never kept by it; the crit's shake writes it, zero at rest.")]
        public CinemachineCameraOffset CameraOffset = null!;

        /// <summary>
        /// What the camera shows, in the view root's space. The camera moves and zooms at the end of a frame, so whoever asks
        /// before it gets the last frame's. Neither the camera nor the view root is turned.
        /// </summary>
        public Rect ScreenRect()
        {
            float halfHeight = Camera.orthographicSize;
            Vector2 middle = ViewRoot.InverseTransformPoint(Camera.transform.position);
            Vector2 half = ViewRoot.InverseTransformVector(new Vector3(halfHeight * Camera.aspect, halfHeight, 0f));
            return new Rect(middle - half, 2f * half);
        }
    }
}
