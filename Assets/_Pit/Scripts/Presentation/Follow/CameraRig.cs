using Pit.Presentation.Units;
using UnityEngine;

namespace Pit.Presentation.Follow
{
    /// <summary>
    /// Points the follow camera: moves <see cref="PresentationScene.CameraTarget"/> to the selected character's drawn view
    /// (with nothing selected it stays where it is) and sets the zoom, the follow camera's orthographic size.
    /// </summary>
    public sealed class CameraRig
    {
        private readonly PresentationScene _scene;
        private readonly PresentationConfig _config;
        private readonly Selection _selection;
        private readonly UnitViews _units;

        public CameraRig(PresentationScene scene, PresentationConfig config, Selection selection, UnitViews units)
        {
            _scene = scene;
            _config = config;
            _selection = selection;
            _units = units;
            SetZoom(config.DefaultZoom);
        }

        /// <summary>The follow camera's orthographic size, in world units.</summary>
        public float CurrentZoom { get; private set; }

        /// <summary>Call after <see cref="UnitViews.Sync"/> and <see cref="Selection.Sync"/> of the same frame.</summary>
        public void Sync()
        {
            if (!_units.TryGetViewPosition(_selection.Selected, out var viewPosition))
            {
                return;
            }

            // Views are placed in the view root's space; the target is a world-space transform.
            _scene.CameraTarget.position = _scene.ViewRoot.TransformPoint(viewPosition);
        }

        /// <summary>Positive steps zoom out (a larger orthographic size), negative steps zoom in.</summary>
        public void Zoom(float steps)
        {
            SetZoom(CurrentZoom + steps * _config.ZoomStep);
        }

        private void SetZoom(float size)
        {
            CurrentZoom = Mathf.Clamp(size, _config.MinZoom, _config.MaxZoom);
            _scene.FollowCamera.Lens.OrthographicSize = CurrentZoom;
        }
    }
}
