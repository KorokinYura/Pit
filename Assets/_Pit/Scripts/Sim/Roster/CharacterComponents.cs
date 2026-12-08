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
    /// died, still a member of its group, while other members of the group are alive out there. A fallen character is not
    /// a unit; Rejoin brings it back. Added disabled at hire (CharacterFactory); from then on enabled and disabled only
    /// through <see cref="FallenMembers"/>, except SaveLoader.RestoreFallen, which after a load restores it with no body.
    /// </summary>
    public struct Fallen : IComponentData, IEnableableComponent
    {
        /// <summary>The tick it died in, for SimConfig.RejoinDelayTicks.</summary>
        public uint Tick;
        /// <summary>Its <see cref="FallenBody"/>; Entity.Null while it has none (right after a load, until its group goes back in).</summary>
        public Entity Body;
    }

    public enum ManualOrderKind
    {
        None = 0,
        Move = 10,
        Attack = 20,
    }

    /// <summary>The player's current order for a manually controlled character.</summary>
    public struct ManualOrder : IComponentData
    {
        public ManualOrderKind Kind;
        public float2 Position;
        public Entity Target;
    }
}
