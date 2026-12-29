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
        /// <summary>
        /// A regeneration: the stat, in hundredths of a point per regeneration step, as points with one decimal, "1.0 / 5 s"; an
        /// amount something gives of it, in whole points without the step, "+2", an item's total too.
        /// </summary>
        PerInterval = 30,
        /// <summary>
        /// A distance something adds to another, in tenths of a tile: "+1 tile", "+1.5 tiles"; an item's total of it
        /// without the plus.
        /// </summary>
        Tiles = 40,
    }
}
