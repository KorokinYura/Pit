using Unity.Entities;

namespace Pit.Sim.Roster
{
    /// <summary>
    /// The body of a fallen character, lying where it died: an entity of its own with LocalTransform and LocationId, like
    /// a ground item. No collider and no unit components, so enemies, autobattle, paths and collisions don't see it; no
    /// PersistentId, as bodies are not saved. Made and destroyed only by <see cref="FallenMembers"/>; the character's
    /// Fallen.Body points back at it. Named apart from BodyLook and the unit view's body layer.
    /// </summary>
    public struct FallenBody : IComponentData
    {
        public Entity Character;
    }
}
