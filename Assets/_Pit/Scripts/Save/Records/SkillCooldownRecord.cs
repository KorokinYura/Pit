namespace Pit.Save.Records
{
    /// <summary>A skill still cooling down when the save was written.</summary>
    public sealed class SkillCooldownRecord
    {
        public int SkillId;
        /// <summary>
        /// Ticks from the saved Tick until the skill is ready; the loader restores the clock, so the wait is the same after
        /// a load.
        /// </summary>
        public uint RemainingTicks;
    }
}
