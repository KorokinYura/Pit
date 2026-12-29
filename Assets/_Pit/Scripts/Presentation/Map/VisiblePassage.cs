using Pit.Sim.Content;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Presentation.Map
{
    /// <summary>A passage of the watched location that a group can go through now, and the mark over it; it never moves.</summary>
    public readonly struct VisiblePassage
    {
        public readonly Entity Entity;
        /// <summary>The location it leads to.</summary>
        public readonly ContentId Target;
        /// <summary>Its place, local to the watched location, in tiles.</summary>
        public readonly float2 LocalPosition;
        /// <summary>Where its entrance is drawn.</summary>
        public readonly PassageArea Area;
        public readonly PassageMark View;

        public VisiblePassage(Entity entity, ContentId target, float2 localPosition, in PassageArea area, PassageMark view)
        {
            Entity = entity;
            Target = target;
            LocalPosition = localPosition;
            Area = area;
            View = view;
        }
    }
}
