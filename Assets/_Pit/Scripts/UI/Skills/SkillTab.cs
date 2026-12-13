namespace Pit.UI.Skills
{
    /// <summary>The skills window's tabs, in their order from the left.</summary>
    public enum SkillTab
    {
        /// <summary>The known active skills, by category; the window opens on it.</summary>
        Active = 0,
        /// <summary>The known passive skills, by category.</summary>
        Passive = 1,
        /// <summary>The class's skills not known yet, with what learning each takes.</summary>
        Learn = 2,
    }
}
