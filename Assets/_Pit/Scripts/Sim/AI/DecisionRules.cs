using Unity.Entities;

namespace Pit.Sim.AI
{
    /// <summary>Singleton with values the AI decision systems share, and the rules they decide by.</summary>
    public struct DecisionRules : IComponentData
    {
        /// <summary>An idle enemy farther than this from its home walks back.</summary>
        public float ReturnHomeDistance;
        /// <summary>
        /// An enemy goes for its attacker beyond its aggro range (LastAttacker) until this many ticks have passed since
        /// the last hit, then it walks home; at least 1.
        /// </summary>
        public int RetaliationTicks;
        /// <summary>
        /// An enemy keeps after a target it would lose, for this many ticks since it last held that one with deep water on the
        /// straight line between them (RoundWaterTarget), so that it gets round the water; at least 1.
        /// </summary>
        public int WaterChaseTicks;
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
        /// A character on autobattle whose path to its target (an enemy, or the body of a dead member to raise) failed does
        /// not walk to that one again for this many ticks (DroppedTarget); at least 1.
        /// </summary>
        public int UnreachableRetryTicks;

        /// <summary>
        /// Whether a member this far from its leader (edge distance) is with its group: an idle one farther away walks
        /// back to it (KeepToLeader), and one on its way back to its group (Rejoining) is back once within (RejoinArrivalSystem).
        /// </summary>
        public bool IsWithinRegroup(float edgeDistance)
        {
            return edgeDistance <= RegroupDistance;
        }
    }
}
