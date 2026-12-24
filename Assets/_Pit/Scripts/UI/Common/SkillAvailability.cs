namespace Pit.UI.Common
{
    /// <summary>
    /// What a character lacks for a skill (<see cref="SkillUseCheck"/>); all but <see cref="Usable"/> dim its icon. A stun, which dims it
    /// too, is beside it: the tooltip says what the character lacks in a stun as well.
    /// </summary>
    public enum SkillAvailability
    {
        /// <summary>No item left or its requirements not met, whatever the mana: waiting doesn't help.</summary>
        Blocked = 0,
        /// <summary>The only thing missing is mana, which comes back.</summary>
        LacksMana = 1,
        Usable = 2,
    }
}
