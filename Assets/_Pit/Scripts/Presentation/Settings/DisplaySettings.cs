namespace Pit.Presentation.Settings
{
    /// <summary>
    /// The player's display switches. Plain values with no change events: readers poll them each frame
    /// (<see cref="Hits.HitNumbers.Sync"/>). Loaded once at start and saved on every change through
    /// <see cref="ISettingsStore"/>, apart from the game save.
    /// </summary>
    public sealed class DisplaySettings
    {
        public bool ShowDamageNumbers { get; set; } = true;

        public bool ShowHealNumbers { get; set; } = true;
    }
}
