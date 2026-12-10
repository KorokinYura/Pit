using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Roster
{
    /// <summary>A group of characters; <see cref="Location"/> is Entity.Null while it is in the hub.</summary>
    public struct Group : IComponentData
    {
        public Entity Location;
    }

    /// <summary>The name the player sees; on every group. Two groups may share a name.</summary>
    public struct GroupName : IComponentData
    {
        public FixedString32Bytes Value;
    }

    public struct GroupMemberEntry : IBufferElementData
    {
        public Entity Character;
    }

    /// <summary>Singleton: the group the player is watching; Entity.Null is the hub view.</summary>
    public struct ObservedGroup : IComponentData
    {
        public Entity Group;
    }
}
