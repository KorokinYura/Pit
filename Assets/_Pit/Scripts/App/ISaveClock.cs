namespace Pit.App
{
    /// <summary>The real time the autosave's timer counts (decision 66); a seam, so tests move it by hand.</summary>
    public interface ISaveClock
    {
        /// <summary>Seconds of real time, unscaled: a paused game still autosaves.</summary>
        float Now { get; }
    }
}
