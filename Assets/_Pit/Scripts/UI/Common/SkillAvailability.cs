namespace Pit.UI.Common
{
    /// <summary>Whether a character can use a skill now (<see cref="SkillUseCheck"/>); all but <see cref="Usable"/> dim its icon.</summary>
    public enum SkillAvailability
    {
        /// <summary>No item left or its requirements not met, whatever the mana: waiting doesn't help.</summary>
        Blocked = 0,
        /// <summary>The only thing missing is mana, which comes back.</summary>
        LacksMana = 1,
        Usable = 2,
    }
}
