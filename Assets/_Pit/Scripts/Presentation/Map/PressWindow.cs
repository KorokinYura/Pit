using Unity.Mathematics;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// The part of the view root's space whose grass can be pressed: the screen and some more, cut into bins, so that a clump looks
    /// only at the stamps near it. The default one is empty: all grass stands.
    /// </summary>
    internal readonly struct PressWindow
    {
        // Bins of 64 by 32 art pixels, about as large as a patch. Plant.shader has the same numbers (BINS_PER_UNIT).
        private const float BinsAside = 1f;
        private const float BinsUp = 2f;
        // A stamp's place is packed in 16 bits on each axis (BinStamps): far more than any screen shows.
        private const float MostSize = 120f;

        public PressWindow(float2 low, float2 high)
        {
            var perUnit = new float2(BinsAside, BinsUp);
            Low = math.floor(low * perUnit) / perUnit;
            Bins = (int2)math.ceil((math.min(high, Low + MostSize) - Low) * perUnit);
        }

        public float2 Low { get; }

        /// <summary>How many bins it has on each axis.</summary>
        public int2 Bins { get; }

        public float2 PerUnit => new float2(BinsAside, BinsUp);

        public float2 High => Low + Bins / PerUnit;

        public bool IsEmpty => math.any(Bins == 0);

        public bool Contains(float2 point)
        {
            return math.all(point >= Low) && math.all(point < High);
        }
    }
}
