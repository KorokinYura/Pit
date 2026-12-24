namespace Pit.ContentAssets
{
    /// <summary>
    /// How a character moves when it uses a skill; presentation only, no rule reads it. The values are saved in the skill assets:
    /// never renumbered.
    /// </summary>
    public enum SwingMotion
    {
        /// <summary>A blow with whatever it holds, and everything without a motion of its own.</summary>
        Strike = 0,
        /// <summary>Draws a bow and lets the string go.</summary>
        Shoot = 10,
        /// <summary>Raises what it holds and lets a spell go.</summary>
        Cast = 20,
    }
}
