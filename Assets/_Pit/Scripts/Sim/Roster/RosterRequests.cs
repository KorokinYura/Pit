using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Skills;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Roster
{
    // Each request lives on its own entity and is destroyed by the system that handles it.

    /// <summary>A hire into the pool; HireRule decides whether it is taken.</summary>
    public struct HireCharacterRequest : IComponentData
    {
        public FixedString64Bytes Name;
        public ContentId ClassId;
        /// <summary>False (the default: Quick start): the look is rolled from the character's own seed.</summary>
        public bool IsLookChosen;
        /// <summary>The character's look when <see cref="IsLookChosen"/>; refused unless AppearanceOptions.IsValid.</summary>
        public Appearance Look;
    }

    /// <summary>
    /// Begins a new game with its first character (StartGameSystem); refused once there is one. The look is always the
    /// player's choice (AppearanceOptions.IsValid).
    /// </summary>
    public struct StartGameRequest : IComponentData
    {
        public FixedString64Bytes Name;
        public ContentId ClassId;
        public Appearance Look;
    }

    /// <summary>Members are listed in the request entity's CreateGroupRequestMember buffer.</summary>
    public struct CreateGroupRequest : IComponentData
    {
        public GroupTargetMode Mode;
        /// <summary>Empty: the default name (<see cref="GroupNames"/>).</summary>
        public FixedString32Bytes Name;
    }

    public struct CreateGroupRequestMember : IBufferElementData
    {
        public Entity Character;
    }

    /// <summary>Puts a character that is in the hub into a group, also one out in a location, or back into the pool with Entity.Null.</summary>
    public struct MoveMemberRequest : IComponentData
    {
        public Entity Character;
        public Entity ToGroup;
    }

    /// <summary>Lets a living character in the hub go for good, its items into the stash; DismissRule decides whether it is taken.</summary>
    public struct DismissCharacterRequest : IComponentData
    {
        public Entity Character;
    }

    /// <summary>Sets the order of a group's members, anywhere; the new order is in the request entity's ReorderGroupRequestMember buffer.</summary>
    public struct ReorderGroupRequest : IComponentData
    {
        public Entity Group;
    }

    public struct ReorderGroupRequestMember : IBufferElementData
    {
        public Entity Character;
    }

    /// <summary>Renames a group, anywhere; names need not be unique.</summary>
    public struct RenameGroupRequest : IComponentData
    {
        public Entity Group;
        public FixedString32Bytes Name;
    }

    public struct DisbandGroupRequest : IComponentData
    {
        public Entity Group;
    }

    public struct SendGroupRequest : IComponentData
    {
        public Entity Group;
        public ContentId LocationId;
    }

    public struct RecallGroupRequest : IComponentData
    {
        public Entity Group;
    }

    /// <summary>Sends the fallen members of a group that is in a location back into it.</summary>
    public struct RejoinGroupRequest : IComponentData
    {
        public Entity Group;
    }

    /// <summary>
    /// Takes a group through a passage of its location that leads to another one (UsePassageSystem); made when a member ordered
    /// there arrives. The hub's passage makes a RecallGroupRequest instead.
    /// </summary>
    public struct UsePassageRequest : IComponentData
    {
        public Entity Group;
        public Entity Passage;
    }

    /// <summary>
    /// Takes a group whose run in a boss location has ended back to where it came from through a passage (UsePassageSystem); made
    /// by BossRunSystem while somebody is alive. Everybody else gets a RecallGroupRequest.
    /// </summary>
    public struct LeaveRunRequest : IComponentData
    {
        public Entity Group;
    }

    /// <summary>Entity.Null switches to the hub view.</summary>
    public struct ObserveGroupRequest : IComponentData
    {
        public Entity Group;
    }

    /// <summary>Always applies; switching resets the character's manual order and a waiting hand use.</summary>
    public struct SetControlModeRequest : IComponentData
    {
        public Entity Character;
        public ControlMode Mode;
    }

    /// <summary>Applies only to a manually controlled character of the observed group in a location.</summary>
    public struct ManualMoveRequest : IComponentData
    {
        public Entity Character;
        /// <summary>World position.</summary>
        public float2 Position;
    }

    /// <summary>Applies only to a manually controlled character of the observed group, against a living enemy in its location.</summary>
    public struct ManualAttackRequest : IComponentData
    {
        public Entity Character;
        public Entity Target;
    }

    /// <summary>
    /// Applies only to a manually controlled character of the observed group, after another living member of it in its location.
    /// </summary>
    public struct ManualFollowRequest : IComponentData
    {
        public Entity Character;
        public Entity Ally;
    }

    /// <summary>
    /// Walk up to an NPC of the character's location that gives quests, and talk to it, or to an open passage of it, and take the
    /// group through (UsePassageRequest). Applies only to a manually controlled character of the observed group.
    /// </summary>
    public struct ManualApproachRequest : IComponentData
    {
        public Entity Character;
        public Entity Target;
    }

    /// <summary>
    /// Applies only to a manually controlled character of the observed group: it breaks off what it does, drops its orders and its
    /// hand use, and holds the place it stands at. Applied before the other orders of its tick, so one given in the same tick stays.
    /// </summary>
    public struct ManualStopRequest : IComponentData
    {
        public Entity Character;
    }

    /// <summary>
    /// Uses a skill-bar slot once by hand; applies only to a manually controlled character of the observed group, alive in
    /// a location. Names the skill or the item the player saw in the slot: a slot that holds something else by now is
    /// refused. A move, follow, attack or approach order of the same tick counts as the later command, whichever was sent first: a busy
    /// character's skill is dropped by it, a free one's goes before it.
    /// </summary>
    public struct UseSkillBarSlotRequest : IComponentData
    {
        public Entity Character;
        public int Slot;
        public ContentId SkillId;
        public ContentId ItemId;
        /// <summary>What the player pointed at; none is right only for a skill that goes at once, one that needs pointing is refused.</summary>
        public SkillAim Aim;
    }

    /// <summary>
    /// Uses one consumable of the character's own inventory by hand, on its skill bar or not, by the rules of
    /// <see cref="UseSkillBarSlotRequest"/>, with which it is handled. It names the item alone: any stack of it will do, a locked one too.
    /// </summary>
    public struct UseBagItemRequest : IComponentData
    {
        public Entity Character;
        public ContentId ItemId;
        /// <summary>The dead member the player pointed at, for an item that raises one.</summary>
        public SkillAim Aim;
    }

    /// <summary>
    /// Puts a non-basic class skill or a consumable item (never both) into a skill-bar slot, anywhere; both none clear
    /// it. The same skill or item in another slot moves here. A switched-on toggle left on no slot is switched off.
    /// </summary>
    public struct SetSkillBarSlotRequest : IComponentData
    {
        public Entity Character;
        public int Slot;
        public ContentId SkillId;
        public ContentId ItemId;
        public bool IsLooped;
    }

    /// <summary>
    /// Swaps two skill-bar slots with everything each holds, anywhere. Names the skill or the item the player saw in each:
    /// if either holds something else by now, the swap is refused.
    /// </summary>
    public struct SwapSkillBarSlotsRequest : IComponentData
    {
        public Entity Character;
        public int From;
        public ContentId FromSkillId;
        public ContentId FromItemId;
        public int To;
        public ContentId ToSkillId;
        public ContentId ToItemId;
    }

    /// <summary>Sets one of a character's thresholds (0…100), anywhere: its HealThreshold or its ManaThreshold, by <see cref="Kind"/>.</summary>
    public struct SetThresholdRequest : IComponentData
    {
        public Entity Character;
        public ThresholdKind Kind;
        public int Percent;
    }

    /// <summary>Sets a character's SearchRadius, anywhere; clamped to the config's range.</summary>
    public struct SetSearchRadiusRequest : IComponentData
    {
        public Entity Character;
        public float Value;
    }

    /// <summary>Switches one of the things a character does by itself, anywhere: its AutoAttack or its AutoLoot, by <see cref="Kind"/>.</summary>
    public struct SetAutoActionRequest : IComponentData
    {
        public Entity Character;
        public AutoActionKind Kind;
        public bool IsOn;
    }

    /// <summary>Sets a character's whole look, anywhere; an unknown option or a beard on a female body is rejected.</summary>
    public struct SetAppearanceRequest : IComponentData
    {
        public Entity Character;
        public Appearance Value;
    }

    /// <summary>Sets a group's autobattle target mode, anywhere.</summary>
    public struct SetGroupTacticsRequest : IComponentData
    {
        public Entity Group;
        public GroupTargetMode Mode;
    }
}
