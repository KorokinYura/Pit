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
        /// The seconds the follow camera counts in this frame: the game's, but real ones while the game is paused, so it still gets
        /// to whom it follows (<see cref="Follow.CameraRig"/> tells Cinemachine the same).
        /// </summary>
        public float CameraSeconds => Time.timeScale > 0f ? Time.deltaTime : Time.unscaledDeltaTime;

        /// <summary>
        /// A screen point in the view root's space, on the views' plane: the camera is orthographic and looks along +z, so the depth
        /// doesn't change the point.
        /// </summary>
        public Vector3 ViewPointAt(Vector2 screenPosition)
        {
            var worldPoint = Camera.ScreenToWorldPoint(new Vector3(screenPosition.x, screenPosition.y, 0f));
            var viewPoint = ViewRoot.InverseTransformPoint(worldPoint);
            viewPoint.z = 0f;
            return viewPoint;
        }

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
        /// What the camera will show at the end of this frame, or more, for whoever must be ready for it; ask once
        /// <see cref="CameraTarget"/> and the zoom are the frame's. The camera takes its new zoom then, and goes some of the way to
        /// its target: as much as the follow camera's damping lets it, or all of it when a pan took it along. The shake
        /// (<see cref="CameraOffset"/>) is not in it. Allocates nothing.
        /// </summary>
        /// <param name="isNewMap">Another map is drawn: the camera jumps to its target.</param>
        /// <param name="deltaTime">The frame's seconds as the follow camera counts them: <see cref="CameraSeconds"/>.</param>
        public Rect NextScreenRect(bool isNewMap, float deltaTime)
        {
            var screen = ScreenRect();
            float zoomOut = FollowCamera.Lens.OrthographicSize / Camera.orthographicSize;
            if (zoomOut > 1f)
            {
                var center = screen.center;
                screen.size *= zoomOut;
                screen.center = center;
            }

            Vector2 target = ViewRoot.InverseTransformPoint(CameraTarget.position);
            if (isNewMap)
            {
                screen.center = target;
                return screen;
            }

            // A pan moves it by less than half a screen in one frame.
            var way = target - screen.center;
            var most = Vector2.Max(screen.size * 0.5f, DampedWay(way, deltaTime));
            way = Vector2.Max(Vector2.Min(way, most), -most);
            return Rect.MinMaxRect(screen.xMin + Mathf.Min(way.x, 0f), screen.yMin + Mathf.Min(way.y, 0f), screen.xMax + Mathf.Max(way.x, 0f), screen.yMax + Mathf.Max(way.y, 0f));
        }

        /// <summary>How far, on each axis, the follow camera goes of a way in some seconds.</summary>
        private Vector2 DampedWay(Vector2 way, float deltaTime)
        {
            var composer = FollowCamera.GetCinemachineComponent(CinemachineCore.Stage.Body) as CinemachinePositionComposer;
            var length = new Vector3(Mathf.Abs(way.x), Mathf.Abs(way.y), 0f);
            return composer != null ? Damper.Damp(length, composer.Damping, deltaTime) : Vector2.zero;
        }
    }
}
