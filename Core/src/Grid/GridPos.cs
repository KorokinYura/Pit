using System;

namespace Pit.Core.Grid
{
    public readonly struct GridPos : IEquatable<GridPos>
    {
        public GridPos(int x, int y)
        {
            X = x;
            Y = y;
        }

        public int X { get; }
        public int Y { get; }

        /// <summary>Chebyshev distance.</summary>
        public int DistanceTo(GridPos o) => Math.Max(Math.Abs(X - o.X), Math.Abs(Y - o.Y));

        public bool Equals(GridPos other) => X == other.X && Y == other.Y;
        public override bool Equals(object? obj) => obj is GridPos other && Equals(other);
        public override int GetHashCode() => unchecked(X * 397) ^ Y;
        public override string ToString() => "(" + X + "," + Y + ")";

        public static bool operator ==(GridPos a, GridPos b) => a.Equals(b);
        public static bool operator !=(GridPos a, GridPos b) => !a.Equals(b);
    }
}
