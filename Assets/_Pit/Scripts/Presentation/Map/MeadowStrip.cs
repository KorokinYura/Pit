namespace Pit.Presentation.Map
{
    /// <summary>One band across the screen of a meadow's clumps: those whose feet stand in it.</summary>
    internal struct MeadowStrip
    {
        /// <summary>The first of its clumps and their number.</summary>
        public int First;

        /// <inheritdoc cref="First"/>
        public int Count;

        /// <summary>Where the band starts above the map's origin and how high it is, in art pixels.</summary>
        public int Bottom;

        /// <inheritdoc cref="Bottom"/>
        public int Height;
    }
}
