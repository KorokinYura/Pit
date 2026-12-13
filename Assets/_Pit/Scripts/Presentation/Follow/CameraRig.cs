using Pit.Presentation.Map;
using Pit.Presentation.Units;
using Unity.Entities;
using UnityEngine;

namespace Pit.Presentation.Follow
{
    /// <summary>
    /// Points the follow camera: moves <see cref="PresentationScene.CameraTarget"/> to the selected character's drawn view
    /// (with nothing selected it stays where it is) and sets the zoom, the follow camera's orthographic size. A pan
    /// frees the camera from the selection until <see cref="Follow"/> or another character is selected. Entering the hub
    /// view moves the target to the hub's entry (the village gate) and frees it: in the hub it never follows (a selection
    /// change or Follow does nothing) and only pans; leaving the hub view for a location follows again.
    /// </summary>
    public sealed class CameraRig
    {
        private readonly PresentationScene _scene;
        private readonly PresentationConfig _config;
        private readonly Selection _selection;
        private readonly UnitViews _units;
        private readonly WatchedLocation _watched;
        private readonly IsoProjection _projection;
        private Entity _followed;
        private bool _isInHub;

        public CameraRig(PresentationScene scene, PresentationConfig config, Selection selection, UnitViews units, WatchedLocation watched, IsoProjection projection)
        {
            _scene = scene;
            _config = config;
            _selection = selection;
            _units = units;
            _watched = watched;
            _projection = projection;
            SetZoom(config.DefaultZoom);
        }

        /// <summary>The follow camera's orthographic size, in world units.</summary>
        public float CurrentZoom { get; private set; }

        /// <summary>
        /// Panned away (false) or following the selected character (true, also at the start and whenever another
        /// character is selected).
        /// </summary>
        public bool IsFollowing { get; private set; } = true;

        /// <summary>
        /// Call after <see cref="UnitViews.Sync"/> and <see cref="Selection.Sync"/> of the same frame. A change of the
        /// selected character makes the camera follow again.
        /// </summary>
        public void Sync()
        {
            if (_watched.Changed && _watched.IsHub && !_isInHub)
            {
                MoveTo(_scene.ViewRoot.TransformPoint(_projection.ToView(_watched.Entry)));
                IsFollowing = false;
            }
            else if (!_watched.IsHub && _isInHub)
            {
                // Back from the hub view: the selection is followed again.
                IsFollowing = true;
            }

            _isInHub = _watched.IsHub;
            if (_isInHub)
            {
                // Nothing is followed in the village; a selection made there isn't a change once it is left.
                _followed = _selection.Selected;
                return;
            }

            if (_selection.Selected != _followed)
            {
                _followed = _selection.Selected;
                IsFollowing = true;
            }

            if (!IsFollowing || !_units.TryGetViewPosition(_selection.Selected, out var viewPosition))
            {
                return;
            }

            // Views are placed in the view root's space; the target is a world-space transform.
            _scene.CameraTarget.position = _scene.ViewRoot.TransformPoint(viewPosition);
        }

        /// <summary>
        /// Moves the camera against a drag of the pointer, so the ground under it follows it (1:1 at a
        /// <see cref="PresentationConfig.PanSpeed"/> of 1), and stops following.
        /// </summary>
        public void Pan(Vector2 screenDelta)
        {
            var camera = _scene.Camera;
            if (camera.pixelHeight <= 0)
            {
                return;
            }

            // Orthographic: the screen's height shows twice the orthographic size.
            float worldPerPixel = 2f * camera.orthographicSize / camera.pixelHeight;
            var view = camera.transform;
            var worldDelta = (view.right * screenDelta.x + view.up * screenDelta.y) * worldPerPixel;
            MoveTo(_scene.CameraTarget.position - worldDelta * _config.PanSpeed);
            IsFollowing = false;
        }

        /// <summary>Follows the selected character again; nothing in the hub view.</summary>
        public void Follow()
        {
            if (_watched.IsHub)
            {
                return;
            }

            IsFollowing = true;
        }

        /// <summary>Positive steps zoom out (a larger orthographic size), negative steps zoom in.</summary>
        public void Zoom(float steps)
        {
            SetZoom(CurrentZoom + steps * _config.ZoomStep);
        }

        /// <summary>Moves the target, and the follow camera with it at once, so the composer's damping doesn't trail it.</summary>
        private void MoveTo(Vector3 position)
        {
            var target = _scene.CameraTarget;
            var delta = position - target.position;
            target.position = position;
            _scene.FollowCamera.OnTargetObjectWarped(target, delta);
        }

        private void SetZoom(float size)
        {
            CurrentZoom = Mathf.Clamp(size, _config.MinZoom, _config.MaxZoom);
            _scene.FollowCamera.Lens.OrthographicSize = CurrentZoom;
        }
    }
}
