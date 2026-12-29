using Unity.Entities;

namespace Pit.Sim.Locations
{
    /// <summary>
    /// A character has walked up to an NPC on the player's order (ManualOrderKind.Approach); made once, in the tick it arrives. The
    /// window reads LastTalk instead, which outlives the tick.
    /// </summary>
    public struct TalkedEvent : IComponentData
    {
        public Entity Character;
        public Entity Npc;
    }
}
