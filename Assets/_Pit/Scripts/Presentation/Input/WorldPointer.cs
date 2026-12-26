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
    /// are hit where they are drawn (<see cref="VisibleUnit.PickBounds"/>: the bounds of the look's first idle frame
    /// on the unit's feet), where they are drawn this frame; a dead member's body is hit on its
    /// drawn figure alone (<see cref="Bodies.TryPick"/>).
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
        /// The unit whose drawn body holds the point (the one drawn in front: the lower feet on screen first, then the
        /// smaller entity index): an enemy, or a character of the watched group. Characters of other groups are skipped, so
        /// an enemy behind one is still hit, and with nothing else there the point is ground, so an order walks. Off the
        /// map and in the hub view: none.
        /// </summary>
        public PointerHit Pick(Vector2 screenPosition)
        {
            if (!_watched.IsLocation)
            {
                return default;
            }

            var viewPoint = ViewPointAt(screenPosition);
            if (TryFindUnit(viewPoint, null, out var unit))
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

        /// <summary>
        /// The front-most enemy (<see cref="TeamKind.Enemies"/>) or character of the watched group whose drawn body holds the point,
        /// whoever else stands in front of it; false for nobody and in the hub view.
        /// </summary>
        public bool TryPickUnit(Vector2 screenPosition, TeamKind team, out Entity unit)
        {
            unit = Entity.Null;
            if (!_watched.IsLocation || !TryFindUnit(ViewPointAt(screenPosition), team, out var found))
            {
                return false;
            }

            unit = found.Entity;
            return true;
        }

        /// <summary>
        /// The dead member of the watched group whose drawn figure holds the point, for what raises one; <see cref="Pick"/>
        /// never finds a body, so nothing else can be done to it. False in the hub view.
        /// </summary>
        public bool TryPickBody(Vector2 screenPosition, out Entity character)
        {
            character = Entity.Null;
            return _watched.IsLocation && _units.TryPickBody(ViewPointAt(screenPosition), out character);
        }

        /// <summary>Whether <see cref="TryPickBody"/> would find this character with the point on its body. False in the hub view.</summary>
        public bool HasBodyOf(Entity character)
        {
            return _watched.IsLocation && _units.HasBodyOf(character);
        }

        /// <summary>Whether a body lies here that can still be raised, wherever the point is. False in the hub view.</summary>
        public bool HasBodyToRaise()
        {
            return _watched.IsLocation && _units.HasBodyToRaise();
        }

        /// <summary>The ground under a screen point, local to the watched location, whatever stands there; off the map it goes on past the edge.</summary>
        public float2 GroundAt(Vector2 screenPosition)
        {
            return _projection.ToLocal(ViewPointAt(screenPosition));
        }

        /// <summary>A screen point in the view root's space, on the views' plane.</summary>
        private Vector3 ViewPointAt(Vector2 screenPosition)
        {
            // Orthographic and looking along +z: the depth doesn't change the point.
            var worldPoint = _scene.Camera.ScreenToWorldPoint(new Vector3(screenPosition.x, screenPosition.y, 0f));
            var viewPoint = _scene.ViewRoot.InverseTransformPoint(worldPoint);
            viewPoint.z = 0f;
            return viewPoint;
        }

        /// <summary>The front-most enemy or watched-group character whose drawn body holds the point.</summary>
        /// <param name="wanted">Only units of this team; null for both.</param>
        private bool TryFindUnit(Vector3 viewPoint, TeamKind? wanted, out VisibleUnit found)
        {
            found = default;
            bool isFound = false;
            float frontFeet = float.MaxValue;
            // Asked every frame while a unit is aimed at: a foreach over the interface would allocate its enumerator.
            var visible = _units.Visible;
            for (int i = 0; i < visible.Count; i++)
            {
                var unit = visible[i];
                if (unit.Team != TeamKind.Enemies && !(unit.IsCharacter && unit.Group == _watched.Group))
                {
                    continue;
                }

                if ((wanted is { } team && unit.Team != team) || !unit.PickBounds.Contains(viewPoint))
                {
                    continue;
                }

                // Lower feet on screen are drawn in front.
                float feet = unit.Feet.y;
                bool isInFront = feet < frontFeet || (feet == frontFeet && unit.Entity.Index < found.Entity.Index);
                if (!isInFront)
                {
                    continue;
                }

                found = unit;
                frontFeet = feet;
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
