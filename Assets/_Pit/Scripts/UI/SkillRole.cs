namespace Pit.UI
{
    /// <summary>What a skill is for; it colors the skill's slot (<see cref="SkillRoleColors"/>).</summary>
    public enum SkillRole
    {
        /// <summary>No skill: an empty slot or an item.</summary>
        None = 0,
        Attack = 10,
        Buff = 20,
        Support = 30,
        Passive = 40,
    }
}
