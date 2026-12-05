using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Presentation.Input
{
    /// <summary>What the pointer is over in the watched location.</summary>
    public readonly struct PointerHit
    {
        public readonly PointerHitKind Kind;
        /// <summary>The unit under the pointer for <see cref="PointerHitKind.OwnCharacter"/> and <see cref="PointerHitKind.Enemy"/>; otherwise Entity.Null.</summary>
        public readonly Entity Unit;
        /// <summary>The ground under the pointer, local to the watched location, in tiles; for a unit, the unit's position.</summary>
        public readonly float2 LocalPosition;

        public PointerHit(PointerHitKind kind, Entity unit, float2 localPosition)
        {
            Kind = kind;
            Unit = unit;
            LocalPosition = localPosition;
        }
    }
}
