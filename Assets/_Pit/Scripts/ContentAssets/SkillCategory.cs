namespace Pit.ContentAssets
{
    /// <summary>
    /// How the skills window groups a skill under its headers; presentation only, no rule reads it. Active skills take
    /// the first five, passive ones the three from <see cref="Class"/>. The values are saved in the skill assets: never
    /// renumbered.
    /// </summary>
    public enum SkillCategory
    {
        /// <summary>A skill no window lists: an enemy's, a consumable's use skill, a class's basic attack.</summary>
        None = 0,
        Physical = 10,
        Magic = 20,
        Buff = 30,
        Debuff = 40,
        Toggle = 50,
        Class = 110,
        Weapon = 120,
        Items = 130,
    }
}
