using Pit.Presentation.Map;
using Pit.Presentation.Units;
using Pit.Sim.Physics;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.Presentation.Input
{
    /// <summary>
    /// What a screen point shows in the watched location: a unit's drawn body, the ground of the map, or nothing. Bodies
    /// are hit where they are drawn (a body-wide circle standing on the unit's feet), as of the newest tick.
    /// </summary>
    public sealed class WorldPointer
    {
        private readonly PresentationScene _scene;
        private readonly IsoProjection _projection;
        private readonly WatchedLocation _watched;
        private readonly UnitViews _units;

        public WorldPointer(PresentationScene scene, IsoProjection projection, WatchedLocation watched, UnitViews units)
        {
            _scene = scene;
            _projection = projection;
            _watched = watched;
            _units = units;
        }

        /// <summary>
        /// The unit whose body holds the point (the nearest body center first, then the smaller entity index): an enemy,
        /// or a character of the watched group. Characters of other groups are skipped, so an enemy behind one is still
        /// hit, and with nothing else there the point is ground, so a click walks. Off the map and in the hub view: none.
        /// </summary>
        public PointerHit Pick(Vector2 screenPosition)
        {
            if (!_watched.IsLocation)
            {
                return default;
            }

            // Orthographic and looking along +z: the depth doesn't change the point, so it goes onto the views' plane.
            var worldPoint = _scene.Camera.ScreenToWorldPoint(new Vector3(screenPosition.x, screenPosition.y, 0f));
            var viewPoint = _scene.ViewRoot.InverseTransformPoint(worldPoint);
            viewPoint.z = 0f;

            if (TryFindBody(viewPoint, out var unit))
            {
                var kind = unit.Team == TeamKind.Enemies ? PointerHitKind.Enemy : PointerHitKind.OwnCharacter;
                return new PointerHit(kind, unit.Entity, unit.LocalPosition);
            }

            var localPosition = _projection.ToLocal(viewPoint);
            if (!IsOnMap(localPosition))
            {
                return default;
            }

            return new PointerHit(PointerHitKind.Ground, Entity.Null, localPosition);
        }

        /// <summary>The nearest enemy or watched-group character whose drawn body holds the point.</summary>
        private bool TryFindBody(Vector3 viewPoint, out VisibleUnit found)
        {
            found = default;
            bool isFound = false;
            float nearest = float.MaxValue;
            foreach (var unit in _units.Visible)
            {
                if (unit.Team != TeamKind.Enemies && !(unit.IsCharacter && unit.Group == _watched.Group))
                {
                    continue;
                }

                float radius = 0.5f * _projection.ToViewWidth(2f * unit.Radius);
                var feet = _projection.ToView(unit.LocalPosition);
                float distance = Vector2.Distance(viewPoint, new Vector2(feet.x, feet.y + radius));
                if (distance > radius)
                {
                    continue;
                }

                bool isNearer = distance < nearest || (distance == nearest && unit.Entity.Index < found.Entity.Index);
                if (!isNearer)
                {
                    continue;
                }

                found = unit;
                nearest = distance;
                isFound = true;
            }

            return isFound;
        }

        private bool IsOnMap(float2 localPosition)
        {
            var size = _watched.Size;
            return localPosition.x >= 0f && localPosition.y >= 0f && localPosition.x < size.x && localPosition.y < size.y;
        }
    }
}
