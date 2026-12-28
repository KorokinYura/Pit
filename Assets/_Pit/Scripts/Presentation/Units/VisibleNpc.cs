using Unity.Entities;

namespace Pit.Presentation.Units
{
    /// <summary>An NPC of the watched location and the view that draws it; it never moves.</summary>
    public readonly struct VisibleNpc
    {
        public readonly Entity Entity;
        public readonly UnitView View;

        public VisibleNpc(Entity entity, UnitView view)
        {
            Entity = entity;
            View = view;
        }
    }
}
