using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Skills
{
    /// <summary>Teaches a living character, anywhere, one of its class's learnable skills, paying its gold and book.</summary>
    public struct LearnSkillRequest : IComponentData
    {
        public Entity Character;
        public ContentId SkillId;
    }
}
