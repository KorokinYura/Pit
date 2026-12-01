using Pit.Sim.Content;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Roster
{
    // Each request lives on its own entity and is destroyed by the system that handles it.

    public struct HireCharacterRequest : IComponentData
    {
        public FixedString64Bytes Name;
        public ContentId ClassId;
    }

    /// <summary>Members are listed in the request entity's CreateGroupRequestMember buffer.</summary>
    public struct CreateGroupRequest : IComponentData
    {
    }

    public struct CreateGroupRequestMember : IBufferElementData
    {
        public Entity Character;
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

    /// <summary>Entity.Null switches to the hub view.</summary>
    public struct ObserveGroupRequest : IComponentData
    {
        public Entity Group;
    }
}
