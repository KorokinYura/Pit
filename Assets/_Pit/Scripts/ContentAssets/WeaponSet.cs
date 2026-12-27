namespace Pit.ContentAssets
{
    /// <summary>
    /// What a character holds, as far as its stance, walk and strikes go: each has clips of its own. The values are saved in the
    /// looks: never renumbered.
    /// </summary>
    public enum WeaponSet
    {
        /// <summary>One one-handed weapon in either hand, with or without a shield, or empty hands; and every look without sets.</summary>
        OneHanded = 0,
        /// <summary>A one-handed weapon in each hand.</summary>
        Dual = 10,
        /// <summary>A two-handed sword or axe.</summary>
        TwoHanded = 20,
        /// <summary>A spear in both hands.</summary>
        Spear = 30,
        /// <summary>A spear beside a shield.</summary>
        SpearShield = 40,
        /// <summary>Every bow.</summary>
        Bow = 50,
        /// <summary>A two-handed staff.</summary>
        Staff = 60,
    }
}
