using Pit.ContentAssets;
using Pit.Presentation.Map;
using Pit.Presentation.Units;
using Unity.Cinemachine;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.Presentation.Follow
{
    /// <summary>
    /// Points the follow camera: moves <see cref="PresentationScene.CameraTarget"/> to the selected character's drawn view,
    /// or to its body's while it lies dead (with nothing selected it stays where it is), and sets the zoom, the follow
    /// camera's orthographic size. A pan frees the camera from the selection until <see cref="Follow"/>, another character
    /// is selected or another location is watched; it never takes the target past the drawn map's outline (its corners are
    /// rounded; a followed character is never held back by it, and a pan that starts past it may stay as far out, but goes
    /// no farther). Entering the hub view moves the target to the hub's entry (the village gate) and frees it: in the
    /// hub it never follows (a selection change or Follow does nothing) and only pans. Entering a location follows again;
    /// while nobody is selected there (a wiped-out group), the target is at the group's first drawn body, or at the
    /// location's entry without one. Either way the picture is on the new target at once: the last map's coordinates mean
    /// nothing on this one.
    /// </summary>
    public sealed class CameraRig
    {
        private readonly PresentationScene _scene;
        private readonly PresentationConfig _config;
        private readonly Selection _selection;
        private readonly UnitViews _units;
        private readonly WatchedLocation _watched;
        private readonly IsoProjection _projection;
        private readonly ContentAssetIndex _assets;
        private readonly CinemachineBrain _brain;
        private Entity _followed;
        private bool _isInHub;
        // The watched location's index as of the last frame; -1 when it was none.
        private int _locationIndex = -1;

        public CameraRig(PresentationScene scene, PresentationConfig config, Selection selection, UnitViews units, WatchedLocation watched, IsoProjection projection, ContentAssetIndex assets)
        {
            _scene = scene;
            _config = config;
            _selection = selection;
            _units = units;
            _watched = watched;
            _projection = projection;
            _assets = assets;
            _brain = scene.Camera.GetComponent<CinemachineBrain>();
            SetZoom(config.DefaultZoom);
        }

        /// <summary>The follow camera's orthographic size, in world units.</summary>
        public float CurrentZoom { get; private set; }

        /// <summary>
        /// Panned away or in the hub view (false), or following the selected character (true, also at the start and
        /// whenever another character is selected or another location is watched).
        /// </summary>
        public bool IsFollowing { get; private set; } = true;

        private bool IsMapDrawn => _watched.IsLocation || _watched.IsHub;

        /// <summary>
        /// Call after <see cref="UnitViews.Sync"/> and <see cref="Selection.Sync"/> of the same frame. A change of the
        /// selected character or of the watched location makes the camera follow again.
        /// </summary>
        public void Sync()
        {
            // In a paused game the camera still goes to whom it follows; at any speed it goes with the game.
            _brain.IgnoreTimeScale = Time.timeScale <= 0f;
            bool isNewPlace = _watched.IsHub ? !_isInHub : _watched.IsLocation && _watched.Index != _locationIndex;
            if (_watched.Changed && isNewPlace)
            {
                EnterMap();
            }
            else if (_watched.Changed)
            {
                // The same map baked again, perhaps smaller.
                MoveTo(KeepOverMap(_scene.CameraTarget.position, 0f));
            }

            if (!_watched.IsHub && _isInHub)
            {
                // Out of the hub view, into a location or into none that can be read.
                IsFollowing = true;
            }

            _isInHub = _watched.IsHub;
            _locationIndex = _watched.Index;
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

            if (!IsFollowing || !TryGetDrawnPosition(_selection.Selected, out var viewPosition))
            {
                return;
            }

            // Views are placed in the view root's space; the target is a world-space transform.
            _scene.CameraTarget.position = _scene.ViewRoot.TransformPoint(viewPosition);
        }

        /// <summary>
        /// Moves the camera against a drag of the pointer, so the ground under it follows it (1:1 at a
        /// <see cref="PresentationConfig.PanSpeed"/> of 1), no farther than the drawn map's edges, and stops following.
        /// From past an edge, where a followed character may stand, it starts without a jump.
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
            var start = _scene.CameraTarget.position;
            MoveTo(KeepOverMap(start - worldDelta * _config.PanSpeed, PastMap(start)));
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

        /// <summary>Where a character is drawn, standing or lying dead: its body goes in the frame its unit comes.</summary>
        private bool TryGetDrawnPosition(Entity character, out Vector3 viewPosition)
        {
            return _units.TryGetViewPosition(character, out viewPosition) || _units.TryGetLyingPosition(character, out viewPosition);
        }

        /// <summary>
        /// The nearest place no more than <paramref name="leeway"/> cells past the drawn map's outline, so a pan slides along
        /// its sides and round its corners; the position itself if it is such a place, or with no map drawn.
        /// </summary>
        private Vector3 KeepOverMap(Vector3 position, float leeway)
        {
            if (!IsMapDrawn)
            {
                return position;
            }

            var local = ToLocal(position);
            var nearest = Outline().Clamp(local);
            float past = math.distance(local, nearest);
            return past <= leeway ? position : ToWorld(math.lerp(nearest, local, leeway / past));
        }

        /// <summary>How far a position lies past the drawn map's outline (cells); 0 within it, or with no map drawn.</summary>
        private float PastMap(Vector3 position)
        {
            if (!IsMapDrawn)
            {
                return 0f;
            }

            var local = ToLocal(position);
            return math.distance(local, Outline().Clamp(local));
        }

        /// <summary>The line the map's surroundings start at; the plain rectangle for a location without an asset.</summary>
        private MapOutline Outline()
        {
            return _assets.TryGetLocation(_watched.Id, out var location) ? location.Edges.OutlineOf(_watched.Size) : new MapOutline(_watched.Size, 0f, 0f);
        }

        /// <summary>
        /// Another map is drawn: the target starts at a body of the watched group, else at the map's entry (always in the
        /// hub view, where no body is drawn); a character to follow takes it on in the same frame. The follow camera's next
        /// update centers on the target. Not a warp, which would keep the way the camera still had to go on the last map.
        /// </summary>
        private void EnterMap()
        {
            _scene.CameraTarget.position = _units.TryGetBodyPosition(_watched.Group, out var bodyPosition)
                ? _scene.ViewRoot.TransformPoint(bodyPosition)
                : ToWorld(_watched.Entry);
            _scene.FollowCamera.CancelDamping();
            IsFollowing = !_watched.IsHub;
        }

        /// <summary>A position in the scene's space in the drawn map's cells.</summary>
        private float2 ToLocal(Vector3 position)
        {
            return _projection.ToLocal(_scene.ViewRoot.InverseTransformPoint(position));
        }

        /// <summary>A local position of the drawn map in the scene's space, where the target lives.</summary>
        private Vector3 ToWorld(float2 localPosition)
        {
            return _scene.ViewRoot.TransformPoint(_projection.ToView(localPosition));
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
