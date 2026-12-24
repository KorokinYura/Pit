using Pit.Sim.Combat;
using Pit.Sim.Content;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Roster
{
    /// <summary>A hired character. It lives for the whole game; unit components come and go as it travels.</summary>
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
        /// before and a skill used on it by hand (both SkillHits.HasFallenSinceStart). A character that never fell has
        /// the tick 0, before every launch, hit, taunt and use. Of a living unit asked through
        /// LivingUnits.IsStillAliveInLocationOf.
        /// </summary>
        public readonly bool HasFallenSince(uint tick) => Tick >= tick;
    }

    /// <summary>
    /// Enabled while the character, back from a Rejoin or a resurrection, is on its way to its group: it leads only when every living
    /// member of its group is on its way (GroupLeaders) and, on autobattle, decides as a member in defend mode.
    /// RejoinRaise and ReviveSystem enable it on each member they raise; RejoinArrivalSystem disables it once the member is back with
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
    }

    /// <summary>
    /// What the waiting use of a ManualOrder does while the unit, the body or the point the player named is out of the
    /// skill's reach.
    /// </summary>
    public enum UseWalk : byte
    {
        /// <summary>It has not walked yet, and will: a new use, also one that waits for a swing.</summary>
        Allowed = 0,
        /// <summary>The character walks for it; a new move or attack order drops the use.</summary>
        Walking = 10,
        /// <summary>Walking, and the last path search found no way: a second one in a row ends the use.</summary>
        SearchFailed = 20,
        /// <summary>A move or attack order given while the use waited took the walk away: out of reach the use is refused.</summary>
        Forbidden = 30,
    }

    /// <summary>
    /// The player's current order for a manually controlled character: a move or attack order, and beside it a skill-bar
    /// slot used by hand, used once: in the same tick, when the swing in progress ends, or when the character has walked up to
    /// the one, or the point, the player named. The order and the use are set and end each on its own, except that the
    /// walk ends a move order and a new order drops a use the character walks for.
    /// </summary>
    public struct ManualOrder : IComponentData
    {
        public ManualOrderKind Kind;
        public float2 Position;
        public Entity Target;
        /// <summary>The waiting use's skill; none for an item's use or with no use waiting.</summary>
        public ContentId UseSkillId;
        /// <summary>The waiting use's consumable; none for a skill's use or with no use waiting.</summary>
        public ContentId UseItemId;
        /// <summary>What the player pointed at with the waiting use, as it was clicked.</summary>
        public SkillAim UseAim;
        /// <summary>Whether the character may walk for the waiting use, or does so already.</summary>
        public UseWalk UseWalk;
        /// <summary>
        /// In range, but with its line or way blocked, was what the walk for the waiting use was for in the last tick: should the
        /// one named be too close in the next, the words name that (ManualOrders).
        /// </summary>
        public bool IsWayBlocked;
        /// <summary>
        /// The walk for the waiting use goes to <see cref="UseStand"/>: its place is on deep water, or across it. Chosen once, as
        /// the walk starts.
        /// </summary>
        public bool HasUseStand;
        /// <summary>World position to use the waiting skill from, the center of a cell; read only with <see cref="HasUseStand"/>.</summary>
        public float2 UseStand;
        /// <summary>How many ticks in a row the character has stood still covering <see cref="UseStand"/>, short of its center.</summary>
        public int StandStillTicks;

        public readonly bool HasUse => !UseSkillId.IsNone || !UseItemId.IsNone;

        public readonly bool IsWalkingToUse => UseWalk == UseWalk.Walking || UseWalk == UseWalk.SearchFailed;
    }
}
