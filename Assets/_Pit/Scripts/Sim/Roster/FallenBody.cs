using Unity.Entities;

namespace Pit.Sim.Roster
{
    /// <summary>
    /// The body of a fallen character, lying where it died: an entity of its own with LocalTransform and LocationId, like
    /// a ground item. No collider and no unit components, so enemies, paths and collisions don't see it, and autobattle only
    /// to raise its character (FallenReach); no PersistentId, as bodies are not saved. Made and destroyed only by
    /// <see cref="FallenMembers"/>; the character's Fallen.Body points back at it. Named apart from BodyLook and the unit
    /// view's body layer.
    /// </summary>
    public struct FallenBody : IComponentData
    {
        public Entity Character;
        /// <summary>The tick its character stands up in, once a skill raised it (ReviveSystem); 0 while the body lies.</summary>
        public uint RiseTick;
        /// <summary>The percent of max health and mana it stands up with; 0 while the body lies.</summary>
        public int RisePercent;

        /// <summary>Whether its character already gets up; it is fallen until it stands.</summary>
        public readonly bool IsRising => RiseTick != 0;
    }
}
