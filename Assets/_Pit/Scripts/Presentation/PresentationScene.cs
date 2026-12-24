using Unity.Cinemachine;
using UnityEngine;

namespace Pit.Presentation
{
    /// <summary>
    /// The scene objects presentation draws into, and what of the scene the camera shows, now and at the end of the frame. Holds
    /// nothing else: the presentation classes get it injected and do the work.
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

        /// <summary>
        /// What the camera will show at the end of this frame, or more, in the view root's space: it moves only then, and takes its new
        /// zoom. For what must be there when it is first seen. Whatever moved the follow camera with its target (a pan, a step of a
        /// glide) is in it whole, however far; of the way it still trails its target, which it goes damped, half a screen.
        /// </summary>
        /// <param name="isNewMap">The camera jumps to its target on a new map.</param>
        public Rect NextScreenRect(bool isNewMap)
        {
            var size = ScreenRect().size * Mathf.Max(FollowCamera.Lens.OrthographicSize / Camera.orthographicSize, 1f);
            var half = size * 0.5f;
            Vector2 target = ViewRoot.InverseTransformPoint(CameraTarget.position);
            if (isNewMap)
            {
                return new Rect(target - half, size);
            }

            Vector2 place = ViewRoot.InverseTransformPoint(FollowCamera.State.RawPosition);
            var next = place + Vector2.Max(Vector2.Min(target - place, half), -half);
            var min = Vector2.Min(place, next) - half;
            var max = Vector2.Max(place, next) + half;
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }
    }
}
