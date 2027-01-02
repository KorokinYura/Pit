namespace Pit.ContentAssets
{
    /// <summary>
    /// How a character moves when it uses a skill; presentation only, no rule reads it. The values are saved in the skill assets and
    /// the looks: never renumbered.
    /// </summary>
    public enum SwingMotion
    {
        /// <summary>The attack of whatever it holds, a shot for a bow; and everything without a motion of its own.</summary>
        Strike = 0,
        /// <summary>Raises what it holds and lets a spell go.</summary>
        Cast = 20,
        /// <summary>A wide blow in front of the body.</summary>
        Sweep = 30,
        /// <summary>Turns with the weapon held out.</summary>
        Spin = 40,
        /// <summary>One heavy blow from overhead.</summary>
        Heavy = 50,
        /// <summary>Two blows of one use.</summary>
        Double = 60,
        /// <summary>A bow drawn longer and lower than for a plain shot.</summary>
        PowerShot = 70,
        /// <summary>A cry, the weapon raised.</summary>
        Shout = 80,
        /// <summary>A spear driven straight ahead.</summary>
        Thrust = 90,
        /// <summary>A blow with the shield.</summary>
        Bash = 100,
    }
}
