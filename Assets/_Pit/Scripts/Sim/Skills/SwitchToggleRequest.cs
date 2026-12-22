using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Skills
{
    /// <summary>
    /// Switches a toggle skill a living character knows on or off, in the hub and in a location, whoever controls the
    /// character. Switching on also needs the skill on a slot of its skill bar and its weapon requirements met.
    /// </summary>
    public struct SwitchToggleRequest : IComponentData
    {
        public Entity Character;
        public ContentId SkillId;
        public bool IsOn;
        /// <summary>
        /// The sender's count of the player's switches, this one included: of one tick's requests the later press is applied
        /// later.
        /// </summary>
        public ulong PressNumber;
    }
}
