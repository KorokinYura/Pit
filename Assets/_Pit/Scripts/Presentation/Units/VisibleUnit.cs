using Pit.Sim.Physics;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.Presentation.Units
{
    /// <summary>
    /// A unit of the watched location: its state as of the newest tick (not interpolated), for orders and the camera, and
    /// where it is drawn this frame, for picking.
    /// </summary>
    public readonly struct VisibleUnit
    {
        public readonly Entity Entity;
        /// <summary>Position local to the watched location, in tiles.</summary>
        public readonly float2 LocalPosition;
        public readonly TeamKind Team;
        public readonly bool IsCharacter;
        /// <summary>The character's group; Entity.Null for an enemy.</summary>
        public readonly Entity Group;
        /// <summary>Where its feet are drawn this frame, in the view root's space (the view's interpolated position).</summary>
        public readonly Vector2 Feet;
        /// <summary>
        /// Where a click hits the unit, in the view root's space: its look's pick bounds (<see cref="UnitLooks.PickBoundsOf"/>)
        /// scaled as its layers are (not mirrored), standing on <see cref="Feet"/>.
        /// </summary>
        public readonly Rect PickBounds;

        public VisibleUnit(Entity entity, float2 localPosition, TeamKind team, bool isCharacter, Entity group, Vector2 feet, Rect pickBounds)
        {
            Entity = entity;
            LocalPosition = localPosition;
            Team = team;
            IsCharacter = isCharacter;
            Group = group;
            Feet = feet;
            PickBounds = pickBounds;
        }
    }
}
