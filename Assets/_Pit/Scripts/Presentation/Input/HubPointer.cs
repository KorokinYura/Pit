using Pit.Presentation.Map;
using UnityEngine;

namespace Pit.Presentation.Input
{
    /// <summary>
    /// What a screen point shows in the hub view: the building with a window whose drawn strip holds it (the front-most
    /// strip with a kind, so a tree crown or a plain house drawn in front of it doesn't take it), or nothing. Reads the drawn
    /// map's <see cref="PropIndex"/>, never the live tilemap, so the hover's lit strips don't change what it finds. Outside
    /// the hub view: nothing.
    /// </summary>
    public sealed class HubPointer
    {
        private readonly PresentationScene _scene;
        private readonly WatchedLocation _watched;
        private readonly PropIndex _props;

        public HubPointer(PresentationScene scene, WatchedLocation watched, PropIndex props)
        {
            _scene = scene;
            _watched = watched;
            _props = props;
        }

        public PointerHit Pick(Vector2 screenPosition)
        {
            if (!_watched.IsHub)
            {
                return default;
            }

            // Orthographic and looking along +z: the depth doesn't change the point, so it goes onto the views' plane.
            var worldPoint = _scene.Camera.ScreenToWorldPoint(new Vector3(screenPosition.x, screenPosition.y, 0f));
            var viewPoint = (Vector2)_scene.ViewRoot.InverseTransformPoint(worldPoint);
            int prop = _props.FindAt(viewPoint, buildingsOnly: true);
            return prop < 0 ? default : new PointerHit(_props.KindOf(prop));
        }
    }
}
