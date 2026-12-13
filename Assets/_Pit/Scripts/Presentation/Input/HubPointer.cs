using Pit.Presentation.Map;
using Pit.Presentation.Units;
using Pit.Presentation.Village;
using UnityEngine;

namespace Pit.Presentation.Input
{
    /// <summary>
    /// What a screen point shows in the hub view, the front one wins. One of the player's walkers whose drawn body holds
    /// it (the lower feet on screen first, then the smaller index; villagers are scenery and are passed through), unless a
    /// prop drawn in front of that walker's feet holds the point too (the walker is hidden behind it); else the building
    /// with a window whose drawn strip holds it (the front-most strip with a kind, so a tree crown or a plain house drawn
    /// in front of it doesn't take it); else nothing. Reads the drawn walkers and the drawn map's
    /// <see cref="PropIndex"/>, never the live tilemap, so the hover's lit strips don't change what it finds; allocates
    /// nothing. Outside the hub view: nothing.
    /// </summary>
    public sealed class HubPointer
    {
        private readonly PresentationScene _scene;
        private readonly WatchedLocation _watched;
        private readonly PropIndex _props;
        private readonly UnitLooks _looks;
        private readonly HubWalkers _walkers;

        public HubPointer(PresentationScene scene, WatchedLocation watched, PropIndex props, UnitLooks looks, HubWalkers walkers)
        {
            _scene = scene;
            _watched = watched;
            _props = props;
            _looks = looks;
            _walkers = walkers;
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
            var walker = FindWalkerAt(viewPoint);
            if (walker != null && !_props.IsDrawnInFront(viewPoint, walker.View.Position))
            {
                return new PointerHit(PointerHitKind.OwnCharacter, walker.Character, walker.Position);
            }

            int prop = _props.FindAt(viewPoint, buildingsOnly: true);
            return prop < 0 ? default : new PointerHit(_props.KindOf(prop));
        }

        /// <summary>The front-most of the player's drawn walkers whose body holds a point of the view root's space; null for none.</summary>
        private Walker? FindWalkerAt(Vector2 viewPoint)
        {
            if (!_walkers.IsShown)
            {
                return null;
            }

            Walker? found = null;
            var walkers = _walkers.Walkers;
            for (int i = 0; i < walkers.Count; i++)
            {
                var walker = walkers[i];
                var view = walker.View;
                if (walker.IsVillager || view.Look == null)
                {
                    continue;
                }

                var bounds = _looks.PickBoundsOf(view.Look);
                var feet = view.Position;
                if (!new Rect(feet.x + bounds.x, feet.y + bounds.y, bounds.width, bounds.height).Contains(viewPoint))
                {
                    continue;
                }

                if (found == null || feet.y < found.View.Position.y || (feet.y == found.View.Position.y && walker.Index < found.Index))
                {
                    found = walker;
                }
            }

            return found;
        }
    }
}
