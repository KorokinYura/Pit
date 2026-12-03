using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Skills
{
    /// <summary>A skill the character knows: the class skills from the hire (its basic attack aside), then every learned one.</summary>
    [InternalBufferCapacity(0)]
    public struct KnownSkill : IBufferElementData
    {
        public ContentId SkillId;
    }
}
