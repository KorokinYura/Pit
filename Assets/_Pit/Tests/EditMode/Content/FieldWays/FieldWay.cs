using Unity.Mathematics;

namespace Pit.Tests.Content.FieldWays
{
    /// <summary>The way a unit walks between the two cells of a pair: the path movement planned for it, smoothed.</summary>
    public sealed class FieldWay
    {
        /// <param name="points">From the start's middle along the waypoints.</param>
        public FieldWay(FieldPair pair, float2[] points, bool isWhole)
        {
            Pair = pair;
            Points = points;
            IsWhole = isWhole;
            for (int i = 1; i < points.Length; i++)
            {
                Length += math.distance(points[i - 1], points[i]);
            }
        }

        public FieldPair Pair { get; }

        public float2[] Points { get; }

        /// <summary>It leads to the target: neither failed nor partial.</summary>
        public bool IsWhole { get; }

        public float Length { get; }

        /// <summary>How much longer it is than the straight line, in percent.</summary>
        public float DetourPercent => (Length / Pair.Distance - 1f) * 100f;

        public override string ToString() => $"{Pair}: {Pair.Distance:F1} straight, {Length:F1} to walk";
    }
}
