using Unity.Mathematics;

namespace Pit.Tests.Content.FieldWays
{
    /// <summary>Two cells of the shipped field: whoever walks starts in the middle of the first, its target is in that of the second.</summary>
    public readonly struct FieldPair
    {
        public FieldPair(int2 from, int2 to)
        {
            From = from;
            To = to;
        }

        public int2 From { get; }

        public int2 To { get; }

        /// <summary>Between the two middles.</summary>
        public float Distance => math.distance(From, To);

        public override string ToString() => $"({From.x}, {From.y}) to ({To.x}, {To.y})";
    }
}
