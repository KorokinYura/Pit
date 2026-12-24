using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// Decides which clumps a meadow has, row by row, the farthest row first. All in art pixels: a cell is a diamond 64 wide and
    /// 32 high. Feet stand in rows <see cref="RowHeight"/> apart, <see cref="FootWidth"/> apart in a row, on one grid over the
    /// whole map. Whether a clump stands, which one and how high comes from its place alone, so a map looks alike on every visit.
    /// </summary>
    [BurstCompile]
    internal struct PlaceClumps : IJob
    {
        /// <summary>How deep a clump's roots are.</summary>
        public const int RowHeight = 4;

        /// <summary>How wide a clump's roots are.</summary>
        public const int FootWidth = 16;

        /// <summary>How far a cell goes along the screen and up it from its middle.</summary>
        public const int CellAside = 32;

        /// <inheritdoc cref="CellAside"/>
        public const int CellAbove = 16;

        // Each keeps one kind of chance apart from the others.
        private const int RowSeed = 1;
        private const int EdgeSeed = 2;
        private const int HighEdgeSeed = 3;

        /// <summary>The meadow's cells and those around them, row by row (x first), from <see cref="Start"/> on.</summary>
        [ReadOnly] public NativeArray<MeadowCell> Cells;
        public int2 Start;
        public int2 Size;

        /// <summary>The cells clumps are looked for in: within those above by at least the longest reach.</summary>
        public int2 First;
        public int2 End;

        /// <summary>The heights of the clumps' sprites, the lower kind's first.</summary>
        [ReadOnly] public NativeArray<int> SpriteHeights;
        public int LowSprites;

        public MeadowEdge Edge;
        public MeadowEdge HighEdge;

        /// <summary>The meadow's own share a high clump needs at its foot.</summary>
        public float HighShare;
        public float BesideHigh;
        public float2 PatchSize;

        /// <summary>The highest row; a row is <see cref="RowHeight"/> times its number above the map's origin.</summary>
        public int TopRow;
        public NativeList<MeadowClump> Clumps;

        /// <summary>Where each row's clumps start, from the highest row down, and where the last one's end.</summary>
        [WriteOnly] public NativeArray<int> RowStarts;

        public void Execute()
        {
            int rows = RowStarts.Length - 1;
            for (int i = 0; i < rows; i++)
            {
                RowStarts[i] = Clumps.Length;
                AddRow(TopRow - i);
            }

            RowStarts[rows] = Clumps.Length;
        }

        private void AddRow(int row)
        {
            int height = row * RowHeight;
            // Up the screen x + y grows, along it x - y; the cells looked at end where either axis does.
            float sum = (height + RowHeight * 0.5f) / CellAbove;
            float low = math.max(2 * First.x - sum, sum - 2 * End.y) * CellAside;
            float high = math.min(2 * End.x - sum, sum - 2 * First.y) * CellAside;
            int shift = (int)(Mix(new int2(row, 0), RowSeed) % FootWidth);
            for (int x = shift + FootWidth * (int)math.ceil((low - shift) / FootWidth); x < high; x += FootWidth)
            {
                float difference = (float)x / CellAside;
                TryAdd(new int2(x, height), new float2(sum + difference, sum - difference) * 0.5f);
            }
        }

        private void TryAdd(int2 foot, float2 place)
        {
            var kind = CellAt((int2)math.floor(place)).Kind;
            if (kind == MeadowCellKind.Barred || kind == MeadowCellKind.Blocked)
            {
                return;
            }

            var (share, highShare, isByBarred, tint) = SharesAt(place, Edge.Reach);
            uint chance = Mix(foot, 0);
            float noise = EdgeNoise(foot, Edge, EdgeSeed);
            // Where the edge may not fray outwards it frays only inwards: else chance leaves the bare points of the cells.
            if (share + (isByBarred ? math.min(noise, 0f) : noise) <= 0.5f)
            {
                return;
            }

            float height = math.lerp(Edge.EdgeHeight, 1f, math.saturate(2f * share - 1f));
            if (HighEdge.Reach != Edge.Reach)
            {
                highShare = SharesAt(place, HighEdge.Reach).High;
            }

            // Never by the outer edge, where its dark foot would show, and lower where it begins, so there is no step.
            float inside = math.saturate((share - HighShare) / (1f - HighShare));
            bool isHigh = inside > 0f && highShare > 0f && highShare + EdgeNoise(foot, HighEdge, HighEdgeSeed) > 0.5f;
            height *= isHigh
                ? math.lerp(HighEdge.EdgeHeight, 1f, math.min(inside, math.saturate(2f * highShare - 1f)))
                : math.lerp(1f, BesideHigh, math.saturate(2f * highShare));
            int sprite = isHigh
                ? LowSprites + (int)(chance % (uint)(SpriteHeights.Length - LowSprites))
                : (int)(chance % (uint)LowSprites);
            Clumps.Add(new MeadowClump
            {
                Foot = foot,
                Sprite = sprite,
                Height = math.max(1, (int)math.round(SpriteHeights[sprite] * height)),
                Tint = tint,
            });
        }

        /// <summary>
        /// The share of the meadow among the cells around a place and that of the high kind in the meadow, the nearer cells counting
        /// more; whether ground no clump may stand on is among them; and the tint of the meadow's nearest cell.
        /// </summary>
        private (float Meadow, float High, bool IsByBarred, Color32 Tint) SharesAt(float2 place, float reach)
        {
            float all = 0f;
            float meadow = 0f;
            float high = 0f;
            bool isByBarred = false;
            float nearest = 0f;
            Color32 tint = default;
            // The cells whose middles are within reach.
            var from = (int2)math.ceil(place - 0.5f - reach);
            var to = (int2)math.floor(place - 0.5f + reach);
            for (int y = from.y; y <= to.y; y++)
            {
                for (int x = from.x; x <= to.x; x++)
                {
                    float left = 1f - math.lengthsq(new float2(x, y) + 0.5f - place) / (reach * reach);
                    var cell = CellAt(new int2(x, y));
                    if (left <= 0f || cell.Kind == MeadowCellKind.Blocked)
                    {
                        continue;
                    }

                    float weight = left * left;
                    all += weight;
                    isByBarred |= cell.Kind == MeadowCellKind.Barred;
                    if (cell.Kind != MeadowCellKind.Low && cell.Kind != MeadowCellKind.High)
                    {
                        continue;
                    }

                    meadow += weight;
                    high += cell.Kind == MeadowCellKind.High ? weight : 0f;
                    if (weight > nearest)
                    {
                        nearest = weight;
                        tint = cell.Tint;
                    }
                }
            }

            return meadow > 0f ? (meadow / all, high / meadow, isByBarred, tint) : (0f, 0f, isByBarred, tint);
        }

        private MeadowCell CellAt(int2 cell)
        {
            var place = cell - Start;
            return Cells[place.y * Size.x + place.x];
        }

        private float EdgeNoise(int2 foot, in MeadowEdge edge, int seed)
        {
            float own = 2f * Chance(foot, seed) - 1f;
            return edge.PatchNoise * PatchNoise(foot / PatchSize, seed) + edge.OwnNoise * own;
        }

        /// <summary>Smooth noise, -1 to 1, over squares of one.</summary>
        private float PatchNoise(float2 place, int seed)
        {
            var corner = (int2)math.floor(place);
            var share = math.smoothstep(0f, 1f, place - corner);
            float low = math.lerp(Chance(corner, seed), Chance(corner + new int2(1, 0), seed), share.x);
            float high = math.lerp(Chance(corner + new int2(0, 1), seed), Chance(corner + new int2(1, 1), seed), share.x);
            return 2f * math.lerp(low, high, share.y) - 1f;
        }

        /// <summary>0 to 1.</summary>
        private float Chance(int2 place, int seed)
        {
            return (Mix(place, seed) >> 8) / (float)0xffffff;
        }

        /// <summary>math.hash only adds and multiplies: unmixed, its low bits went in steps, and the meadow had diagonal stripes.</summary>
        private uint Mix(int2 place, int seed)
        {
            uint hash = math.hash(new int3(place, seed));
            hash ^= hash >> 15;
            hash *= 0x2c1b3c6du;
            hash ^= hash >> 12;
            hash *= 0x297a2d39u;
            return hash ^ (hash >> 15);
        }
    }
}
