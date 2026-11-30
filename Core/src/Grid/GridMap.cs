namespace Pit.Core.Grid
{
    public sealed class GridMap
    {
        private readonly bool[] _blocked;

        public GridMap(int width, int height)
        {
            Width = width;
            Height = height;
            _blocked = new bool[width * height];
        }

        public int Width { get; }
        public int Height { get; }

        public bool InBounds(GridPos p) => p.X >= 0 && p.Y >= 0 && p.X < Width && p.Y < Height;

        /// <summary>False for out-of-bounds cells.</summary>
        public bool IsWalkable(GridPos p) => InBounds(p) && !_blocked[p.Y * Width + p.X];

        public void SetBlocked(GridPos p, bool blocked)
        {
            if (InBounds(p)) _blocked[p.Y * Width + p.X] = blocked;
        }
    }
}
