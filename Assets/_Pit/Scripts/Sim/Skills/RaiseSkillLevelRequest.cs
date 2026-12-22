using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Skills
{
    /// <summary>Raises a skill a living character knows by one level, anywhere, paying the next level's gold and book.</summary>
    public struct RaiseSkillLevelRequest : IComponentData
    {
        public Entity Character;
        public ContentId SkillId;
    }
}
