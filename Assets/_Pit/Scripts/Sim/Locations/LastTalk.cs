using Unity.Entities;

namespace Pit.Sim.Locations
{
    /// <summary>
    /// The newest talk of the observed group with an NPC (singleton, never saved): kept state, not a one-tick event, so a frame that runs
    /// several ticks still finds it. A new talk has a new Number; of several in one tick it holds the one whose character has the
    /// smallest PersistentId. Another group's arrival leaves it alone (its TalkedEvent is made all the same).
    /// </summary>
    public struct LastTalk : IComponentData
    {
        /// <summary>0 before the first talk; one more in every tick somebody of the observed group talks.</summary>
        public uint Number;
        public Entity Character;
        public Entity Npc;
    }
}
