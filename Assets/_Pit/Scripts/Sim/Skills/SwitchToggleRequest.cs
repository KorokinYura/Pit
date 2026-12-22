using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Skills
{
    /// <summary>Switches a toggle skill a living character knows on or off, anywhere, whoever controls the character.</summary>
    public struct SwitchToggleRequest : IComponentData
    {
        public Entity Character;
        public ContentId SkillId;
        public bool IsOn;
    }
}
