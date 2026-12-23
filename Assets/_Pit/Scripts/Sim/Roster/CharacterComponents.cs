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
        /// (ProjectileFlightSystem), an enemy it hit (EnemyDecisionSystem) or taunted (TauntRule), a
        /// resurrection cast at its fall before (SkillHits.HasFallenSinceStart). A character that never fell
        /// has the tick 0, before every launch, hit and taunt. Of a living unit asked through LivingUnits.IsStillAliveInLocationOf.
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
    /// The player's current order for a manually controlled character: a move or attack order, and beside it a skill-bar
    /// slot used by hand, used once: in the same tick, or when the swing in progress ends. The order and the use are set
    /// and end each on its own.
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

        public readonly bool HasUse => !UseSkillId.IsNone || !UseItemId.IsNone;
    }
}
