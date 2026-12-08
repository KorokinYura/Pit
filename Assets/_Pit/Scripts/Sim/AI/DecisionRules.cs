using Unity.Entities;

namespace Pit.Sim.AI
{
    /// <summary>Singleton with values the AI decision systems share.</summary>
    public struct DecisionRules : IComponentData
    {
        /// <summary>An idle enemy farther than this from its home walks back.</summary>
        public float ReturnHomeDistance;
        /// <summary>A new character's SearchRadius (edge distance).</summary>
        public float DefaultSearchRadius;
        /// <summary>
        /// The smallest SearchRadius a character can have; no enemy attack or enemy-targeted skill reaches farther, so
        /// nothing hits a character from outside its radius (checked at bake).
        /// </summary>
        public float MinSearchRadius;
        /// <summary>The largest SearchRadius a character can have.</summary>
        public float MaxSearchRadius;
        /// <summary>
        /// Defend and focus: a member other than the leader skips enemies farther than its SearchRadius + this from the leader, and
        /// an idle one farther than this from the leader walks back to it (edge distances).
        /// </summary>
        public float RegroupDistance;
        /// <summary>A member walking back to its leader stops this far from it (edge distance); at most RegroupDistance.</summary>
        public float RegroupStopDistance;
        /// <summary>
        /// A character on autobattle whose path to its target failed does not pick that enemy again for this many ticks
        /// (DroppedTarget); at least 1.
        /// </summary>
        public int UnreachableRetryTicks;
    }
}
