using Pit.Sim.Combat;
using Pit.Sim.Content;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Roster
{
    /// <summary>A hired character. It lives until it is dismissed (DismissCharacterSystem); unit components come and go as it travels.</summary>
    public struct Character : IComponentData
    {
        public ContentId ClassId;
        public int Level;
        public long Xp;
    }

    public struct CharacterName : IComponentData
    {
        public FixedString64Bytes Value;
    }

    /// <summary>A new mode is also added to ManualCommandSystem's mode check, which rejects any other value.</summary>
    public enum ControlMode
    {
        Auto = 0,
        Manual = 10,
    }

    public struct Control : IComponentData
    {
        public ControlMode Mode;
    }

    /// <summary>
    /// A skill or a consumable item, never both. An item slot stays when the item runs out and is used again once
    /// the character's inventory holds it.
    /// </summary>
    [InternalBufferCapacity(0)]
    public struct SkillBarSlot : IBufferElementData
    {
        public ContentId SkillId;
        public ContentId ItemId;
        public bool IsLooped;
    }

    /// <summary>The character's group; Entity.Null means it is in the pool.</summary>
    public struct GroupMember : IComponentData
    {
        public Entity Group;
    }

    /// <summary>
    /// Enabled while the character is fallen: it died in its group's location and is dead there, its body lying where it
    /// died, still a member of its group, whether or not other members are alive there (a wiped group lies in its
    /// location until Recall). A fallen character is not a unit; Rejoin, Recall or a resurrection brings it back, and one that is
    /// getting up (FallenBody.IsRising) is fallen until it stands. Added disabled at hire
    /// (CharacterFactory); from then on enabled and disabled only through <see cref="FallenMembers"/>, except
    /// GroupRestorer.RestoreFallen, which after a load restores it with no body.
    /// </summary>
    public struct Fallen : IComponentData, IEnableableComponent
    {
        /// <summary>
        /// The tick it died in, for SimConfig.RejoinDelayTicks. Kept while disabled, for <see cref="HasFallenSince"/>.
        /// </summary>
        public uint Tick;
        /// <summary>Its <see cref="FallenBody"/>; Entity.Null while it has none (right after a load, until its group goes back in).</summary>
        public Entity Body;

        /// <summary>Whether it has been fallen for at least <paramref name="delayTicks"/> (SimConfig.RejoinDelayTicks), so Rejoin takes it.</summary>
        public readonly bool IsPastRejoinDelay(uint tick, int delayTicks) => tick - Tick >= (uint)delayTicks;

        /// <summary>
        /// Whether its last fall was in <paramref name="tick"/> or later, so what was at its life then is over, although a
        /// Rejoin or a resurrection may have raised it since, before anyone saw it dead: a projectile launched at it
        /// (ProjectileFlightSystem), an enemy it hit (EnemyDecisionSystem) or taunted (TauntRule), a resurrection cast at its fall
        /// before, a skill used on it by hand (both SkillHits.HasFallenSinceStart) and one that follows it (SkillHits.IsTargetLost).
        /// A character that never fell has the tick 0, before every launch, hit, taunt and use. Of a living unit asked through
        /// LivingUnits.IsStillAliveInLocationOf.
        /// </summary>
        public readonly bool HasFallenSince(uint tick) => Tick >= tick;
    }

    /// <summary>
    /// Enabled while the character, back from a Rejoin or a resurrection or new in a group that is out, is on its way to its group: it leads only when every living
    /// member of its group is on its way (GroupLeaders) and, on autobattle, decides as a member in defend mode.
    /// RejoinRaise and ReviveSystem enable it on each member they raise, MoveMemberSystem on who joins; RejoinArrivalSystem disables it once the member is back with
    /// its group; FallenMembers.Fall and RecallGroupSystem disable it when the member stops being a unit. Added disabled
    /// at hire (CharacterFactory). Not saved: after a load nobody is on the way.
    /// </summary>
    public struct Rejoining : IComponentData, IEnableableComponent
    {
    }

    public enum ManualOrderKind
    {
        None = 0,
        Move = 10,
        Attack = 20,
        Follow = 30,
        /// <summary>Walk up to an NPC and talk, or to a passage and take the group through; the order ends when the character is there, or can get no nearer.</summary>
        Approach = 40,
    }

    /// <summary>
    /// What the waiting use of a ManualOrder does while the unit, the body or the point the player named is out of the
    /// skill's reach.
    /// </summary>
    public enum UseWalk : byte
    {
        /// <summary>It has not walked yet, and will: a new use, also one that waits for a swing.</summary>
        Allowed = 0,
        /// <summary>The character walks for it; a new order drops the use.</summary>
        Walking = 10,
        /// <summary>Walking, and the last path search found no way: a second one in a row ends the use.</summary>
        SearchFailed = 20,
        /// <summary>A later order that left the use (ManualCommandSystem) took the walk away: out of reach the use is refused.</summary>
        Forbidden = 30,
    }

    /// <summary>
    /// The player's current order for a manually controlled character: a move, attack, follow or approach order, and beside it
    /// a skill-bar slot or a consumable of the bag used by hand, once: in the same tick, when the swing in progress ends, or
    /// when the character has walked up to the one, or the point, the player named. The order and the use are set and end each
    /// on its own, except that the walk ends a move or approach order and a new order drops a use the character walks for, or a
    /// skill that waited. AutoTarget is no order but the AI's own pick (AutoAttack), kept here because it ends with the orders;
    /// IsHoldingPlace outlasts a move or approach order.
    /// </summary>
    public struct ManualOrder : IComponentData
    {
        public ManualOrderKind Kind;
        public float2 Position;
        /// <summary>The enemy to attack, the ally to follow or the NPC or passage to walk up to; Position is then the place at it.</summary>
        public Entity Target;
        /// <summary>The waiting use's skill; none for an item's use or with no use waiting.</summary>
        public ContentId UseSkillId;
        /// <summary>The waiting use's consumable; none for a skill's use or with no use waiting.</summary>
        public ContentId UseItemId;
        /// <summary>What the player pointed at with the waiting use, as it was clicked.</summary>
        public SkillAim UseAim;
        /// <summary>The tick the use was accepted in: a skill of an earlier one has waited, so an order drops it (ManualCommandSystem).</summary>
        public uint UseTick;
        /// <summary>Whether the character may walk for the waiting use, or does so already.</summary>
        public UseWalk UseWalk;
        /// <summary>
        /// In range, but with its line or way blocked, was what the walk for the waiting use was for in the last tick: should the
        /// one named be too close in the next, the words name that (ManualOrders).
        /// </summary>
        public bool IsWayBlocked;

        /// <summary>
        /// The enemy the character attacks by itself while it has no order or stands by the ally it follows (AutoAttack);
        /// Entity.Null for none. A new order ends it, and so does switching the auto-attack off. It may have died, left the
        /// location or been destroyed since.
        /// </summary>
        public Entity AutoTarget;

        /// <summary>
        /// The auto-attack walks to nobody and hits only whom it covers from where the character stands. A move, follow or
        /// stop order sets it. It outlasts a move order, however that ends, and goes with a follow order whose ally died or left; an
        /// attack order ends it, and so does a skill used by hand (no consumable) once the move order is over.
        /// </summary>
        public bool IsHoldingPlace;

        public readonly bool HasUse => !UseSkillId.IsNone || !UseItemId.IsNone;

        public readonly bool IsWalkingToUse => UseWalk == UseWalk.Walking || UseWalk == UseWalk.SearchFailed;
    }
}
