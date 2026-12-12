namespace Pit.UI.Common
{
    /// <summary>How a stat's number is written.</summary>
    public enum StatFormat
    {
        /// <summary>12</summary>
        Whole = 0,
        /// <summary>A number in permille, as percent: 50 is 5.0%.</summary>
        PermilleAsPercent = 10,
        /// <summary>200%</summary>
        Percent = 20,
    }
}
