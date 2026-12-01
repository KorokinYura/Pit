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

    public enum ControlMode
    {
        Auto = 0,
        Manual = 10,
    }

    public struct Control : IComponentData
    {
        public ControlMode Mode;
    }

    [InternalBufferCapacity(0)]
    public struct SkillBarSlot : IBufferElementData
    {
        public ContentId SkillId;
        public bool IsLooped;
    }

    /// <summary>The character's group; Entity.Null means it is in the pool.</summary>
    public struct GroupMember : IComponentData
    {
        public Entity Group;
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
