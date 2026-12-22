namespace Pit.UI.BottomBar
{
    /// <summary>What the toggle skill on a slot is doing.</summary>
    public enum ToggleState
    {
        /// <summary>The slot holds no toggle.</summary>
        None = 0,
        Off = 10,
        On = 20,
        /// <summary>Switched on, but without its effect until it wakes (ActiveToggle.IsAsleep).</summary>
        Asleep = 30,
    }
}
