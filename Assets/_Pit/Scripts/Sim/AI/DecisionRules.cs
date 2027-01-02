using Pit.Sim.Combat;
using Unity.Entities;

namespace Pit.Sim.AI
{
    /// <summary>Singleton with values the AI decision systems share, and the rules they decide by.</summary>
    public struct DecisionRules : IComponentData
    {
        /// <summary>An idle enemy farther than this from its home walks back.</summary>
        public float ReturnHomeDistance;
        /// <summary>
        /// An enemy goes for its attacker (LastAttacker) beyond its aggro range, inside its Territory, until this many ticks have
        /// passed since the last attack, then it walks home; a passive one is angry for as long. At least 1.
        /// </summary>
        public int RetaliationTicks;
        /// <summary>
        /// The share of its maximum health, in percent, that an enemy led out of its Territory regains every second on its way home
        /// (LedOut); 0 gives nothing back.
        /// </summary>
        public int LedOutHealPercent;
        /// <summary>
        /// A unit remembers whom it goes after (ChasedTarget) while its way there is longer than the straight line by more than this
        /// percent; at least 1.
        /// </summary>
        public int DetourPercent;
        /// <summary>How much farther than that way it follows a remembered target, in percent of the way; at least 0.</summary>
        public int ChaseRoomPercent;
        /// <summary>
        /// What a unit that others block pays of the step it could walk, in percent, from 1 to 100: so waiting in a crowd costs little,
        /// and the chase of one blocked for good still ends.
        /// </summary>
        public int BlockedStepPercent;
        /// <summary>
        /// A skill that reaches less than this (edge distance) has to be used beside its target, so its user goes round to it; one that
        /// reaches as far is used from the nearest place that covers the target (Stands). Above the melee ranges.
        /// </summary>
        public float MinStandRange;
        /// <summary>
        /// What one search for such a place may cost while a way to the target exists: the cells it closes and its rays together. With no
        /// way at all it is MovementRules.MaxSearchNodes.
        /// </summary>
        public int StandSearchCells;
        /// <summary>
        /// What all these searches of one tick may cost together, counted the same way, for each decision system; the one that passes it is still
        /// finished. A skill used by hand never waits for it.
        /// </summary>
        public int StandCellsPerTick;
        /// <summary>A new character's SearchRadius (edge distance), and the farthest an enemy's charge that picks the farthest reaches (checked at bake).</summary>
        public float DefaultSearchRadius;
        /// <summary>
        /// The smallest SearchRadius a character can have; no enemy attack or enemy-targeted skill reaches farther, so
        /// nothing hits a character from outside its radius (checked at bake), but for a charge that picks the farthest, which lands
        /// beside it and reaches up to <see cref="DefaultSearchRadius"/>.
        /// </summary>
        public float MinSearchRadius;
        /// <summary>The largest SearchRadius a character can have.</summary>
        public float MaxSearchRadius;
        /// <summary>
        /// How far from its body (edge distance) a manually controlled character without an order looks for an enemy to walk up to
        /// and attack (AutoAttack); at least MinSearchRadius. Its SearchRadius has no part in it.
        /// </summary>
        public float AutoAttackRadius;
        /// <summary>
        /// Defend and focus: a member other than the leader skips enemies farther than its SearchRadius + this from the leader, and
        /// an idle one farther than this from the leader walks back to it (edge distances).
        /// </summary>
        public float RegroupDistance;
        /// <summary>A member walking back to its leader stops this far from it (edge distance); at most RegroupDistance.</summary>
        public float RegroupStopDistance;
        /// <summary>A character ordered to follow an ally walks to it while farther than this from it (edge distance).</summary>
        public float FollowDistance;
        /// <summary>Walking to that ally it stops this far from it (edge distance); at most FollowDistance.</summary>
        public float FollowStopDistance;
        /// <summary>
        /// A character on autobattle whose path to its target (an enemy, or the body of a dead member to raise) failed does
        /// not walk to that one again for this many ticks (DroppedTarget); at least 1.
        /// </summary>
        public int UnreachableRetryTicks;
        /// <summary>
        /// A character on autobattle whose walk to a body or to loot is held up (PathState.IsStuck), or finds no way to loot, while it has somebody to attack
        /// goes on as if that weren't there for this many ticks (DroppedTarget); 1 to UnreachableRetryTicks.
        /// </summary>
        public int HeldUpRetryTicks;

        /// <summary>
        /// Whether the attack an enemy remembers still counts: less than RetaliationTicks ago, whether or not its attacker still
        /// lives. Entity.Null is asked first: the Tick of an enemy nobody has attacked is 0, which is recent in the first ticks.
        /// </summary>
        public bool IsAttackRecent(in LastAttacker last, uint tick)
        {
            return last.Unit != Entity.Null && tick - last.Tick < (uint)RetaliationTicks;
        }

        /// <summary>
        /// Whether a passive enemy fights as an aggressive one: it has a target (its EnemyTarget), or it was attacked lately, itself or
        /// one of its clan near it, whether or not that attacker still lives.
        /// </summary>
        public bool IsAngry(Entity target, in LastAttacker last, uint tick)
        {
            return target != Entity.Null || IsAttackRecent(last, tick);
        }

        /// <summary>
        /// The health, in hundredths of a point, that an enemy led out regains in one tick; rounded up, so a small maximum gets something too.
        /// <paramref name="ticksPerSecond"/> is SimConfig.TicksPerSecond.
        /// </summary>
        public int CalculateLedOutHeal(int maxHp, int ticksPerSecond)
        {
            // In long: a huge maximum times a percent is above int.MaxValue.
            long hundredTicks = 100L * ticksPerSecond;
            return (int)(((long)maxHp * LedOutHealPercent + hundredTicks - 1) / hundredTicks);
        }

        /// <summary>
        /// Whether a member this far from its leader (edge distance) is with its group: one on its way back to its group
        /// (Rejoining) is back once within (RejoinArrivalSystem). An idle one farther away walks back to the leader
        /// (DecisionContext.KeepTo with RegroupDistance): the two must agree, or a member that is back would walk on.
        /// </summary>
        public bool IsWithinRegroup(float edgeDistance)
        {
            return edgeDistance <= RegroupDistance;
        }
    }
}
