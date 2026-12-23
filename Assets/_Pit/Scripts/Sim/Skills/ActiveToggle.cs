using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Skills
{
    /// <summary>
    /// A toggle skill the player switched on (SwitchToggleSystem); a skill missing from the buffer is off. Every character has
    /// the buffer from the hire on, also in the hub and dead: the switch is the player's and outlives death, Rejoin, Recall
    /// and a load, but not leaving the skill bar (SetSkillBarSlotSystem), where the player switches it off. What it does in a
    /// location is ToggleUpkeepSystem's: its effect while awake, none while asleep.
    /// </summary>
    [InternalBufferCapacity(2)]
    public struct ActiveToggle : IBufferElementData
    {
        public ContentId SkillId;
        /// <summary>
        /// Switched on, but without its effect until it wakes: its drain could not be paid, or its requirements are not met.
        /// Only in a location, there also while its character is dead: one a skill raises sleeps on (ReviveSystem). An arrival by
        /// Rejoin and a Recall wake every toggle, since the mana is full then.
        /// </summary>
        public bool IsAsleep;
    }
}
