using Pit.ContentAssets;
using Pit.Presentation.Map;
using Pit.Presentation.Units;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.Presentation.Follow
{
    /// <summary>
    /// Points the follow camera: moves <see cref="PresentationScene.CameraTarget"/> to the selected character's drawn view
    /// (with nothing selected it stays where it is) and sets the zoom, the follow camera's orthographic size. A pan
    /// frees the camera from the selection until <see cref="Follow"/>, another character is selected or another location
    /// is watched; it never takes the target past the drawn map's outline (its corners are rounded; a followed character
    /// is never held back by it, and a pan that starts past it may stay as far out, but goes no farther). Entering the
    /// hub view moves the target to the hub's entry
    /// (the village gate) and frees it: in the hub it never follows (a selection change or Follow does nothing) and only
    /// pans. Entering a location follows again; while nobody can be followed there (a wiped-out group), the target is at
    /// the group's first drawn body, or at the location's entry without one. Either way the picture is on the new target
    /// at once: the last map's coordinates mean nothing on this one. Inside one place the camera never jumps to a character: from
    /// where it looks it glides there (<see cref="PresentationConfig.CameraGlide"/>), however following it came about.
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
        private Entity _followed;
        // Whom the target was on as of the last frame; none while the camera is free or nobody can be followed.
        private Entity _trailed;
        // The glide to that character: the way there was at its start, from the character back to the camera, and its time.
        private Vector3 _way;
        private float _glideSeconds;
        private float _glideTime;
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
        /// <param name="unscaledDeltaTime">Real time: a glide is as long at any game speed and in a paused game.</param>
        public void Sync(float unscaledDeltaTime)
        {
            bool isNewPlace = _watched.IsHub ? !_isInHub : _watched.IsLocation && _watched.Index != _locationIndex;
            bool isEntering = _watched.Changed && isNewPlace;
            if (isEntering)
            {
                EnterMap();
            }
            else if (_watched.Changed)
            {
                // The same map baked again, perhaps smaller.
                var target = _scene.CameraTarget.position;
                var kept = KeepOverMap(target, 0f);
                if (kept != target)
                {
                    MoveTo(kept);
                    // A glide's way was from elsewhere: whoever is followed is glided to from here.
                    _trailed = Entity.Null;
                }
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
                _trailed = Entity.Null;
                return;
            }

            if (_selection.Selected != _followed)
            {
                _followed = _selection.Selected;
                IsFollowing = true;
            }

            if (!IsFollowing || !_units.TryGetViewPosition(_selection.Selected, out var viewPosition))
            {
                // Whoever is followed next is glided to from where the camera is then.
                _trailed = Entity.Null;
                return;
            }

            // Views are placed in the view root's space; the target is a world-space transform.
            var place = _scene.ViewRoot.TransformPoint(viewPosition);
            if (_trailed != _followed)
            {
                _trailed = _followed;
                StartGlide(place, isEntering);
            }

            Trail(place, unscaledDeltaTime);
        }

        /// <summary>
        /// Moves the camera against a drag of the pointer, so the ground under it follows it (1:1 at a
        /// <see cref="PresentationConfig.PanSpeed"/> of 1), no farther than the drawn map's edges, and stops following.
        /// From past an edge, where a followed character may stand, it starts without a jump. A glide ends with it; what the camera
        /// trailed of a walking character's steps it still catches up, damped, as in a pan away from one it followed.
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
            _trailed = Entity.Null;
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
        /// The camera goes to a character it wasn't on: from where it looks now, also in the middle of another glide or while it
        /// still trails somebody who walks. Not on a map just entered, where it is cut to.
        /// </summary>
        private void StartGlide(Vector3 place, bool isCut)
        {
            _glideTime = 0f;
            _glideSeconds = 0f;
            if (isCut)
            {
                return;
            }

            // Without the shake, which is put on after this position.
            var from = _scene.FollowCamera.State.RawPosition;
            // The camera stands off the ground plane, its target on it.
            from.z = place.z;
            _way = from - place;
            _glideSeconds = _config.CameraGlide.SecondsFor(math.distance(ToLocal(from), ToLocal(place)));
        }

        /// <summary>
        /// Puts the target on the followed character, or on the rest of the way to it. The character's own steps are damped by the
        /// follow camera in a glide as they are after it, and only the way that gets shorter is a warp: so the glide ends where the
        /// following goes on, with nothing left to catch up.
        /// </summary>
        private void Trail(Vector3 place, float unscaledDeltaTime)
        {
            var target = _scene.CameraTarget;
            if (_glideTime >= _glideSeconds)
            {
                target.position = place;
                return;
            }

            target.position = place + _way * WayLeft();
            // The frames a far glide starts with may be long ones: the camera would jump over what is to be seen.
            _glideTime += Mathf.Min(unscaledDeltaTime, _config.MaxFadeStep);
            MoveTo(place + _way * WayLeft());
        }

        /// <summary>The share of the glide's way still to go: 1 at its start, 0 at its end, slow at both.</summary>
        private float WayLeft()
        {
            return Mathf.SmoothStep(1f, 0f, _glideTime / _glideSeconds);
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
            // Also with the same character in the new place: no way there begins on the last map.
            _trailed = Entity.Null;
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
