using Pit.Sim.Content;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Presentation.Units
{
    /// <summary>An NPC of the watched location and the view that draws it; it never moves.</summary>
    public readonly struct VisibleNpc
    {
        public readonly Entity Entity;
        public readonly ContentId DefinitionId;
        /// <summary>Where it stands, local to the watched location, in tiles.</summary>
        public readonly float2 LocalPosition;
        public readonly UnitView View;

        public VisibleNpc(Entity entity, ContentId definitionId, float2 localPosition, UnitView view)
        {
            Entity = entity;
            DefinitionId = definitionId;
            LocalPosition = localPosition;
            View = view;
        }
    }
}
