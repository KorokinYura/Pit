using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// Bakes the picture a water's shader reads, a row of cells at a time: at each texel the share of water and of shallow water
    /// among the cells around, the nearer cells counting more. All waters' cells count, so there is no shore between two that touch.
    /// Where no water touches a cell both are 0. The noise comes from the place on the map alone, so a map looks alike on every visit.
    /// </summary>
    [BurstCompile]
    internal struct BakeWater : IJobParallelFor
    {
        /// <summary>A cell's texels on each axis.</summary>
        public const int CellTexels = 8;

        /// <summary>What each cell of the drawn Ground is, row by row (x first), from <see cref="Start"/> on.</summary>
        [ReadOnly] public NativeArray<WaterCellKind> Cells;
        public int2 Start;
        public int2 Size;

        /// <summary>The picture's cells: the first, and how many on the x axis; the job's index counts them on the other.</summary>
        public int2 First;
        public int Width;
        public WaterEdge Edge;

        /// <summary>Row by row, <see cref="Width"/> times <see cref="CellTexels"/> to a row. Each job writes its own rows.</summary>
        [WriteOnly]
        [NativeDisableParallelForRestriction]
        public NativeArray<WaterTexel> Texels;

        public void Execute(int index)
        {
            for (int x = 0; x < Width; x++)
            {
                var cell = First + new int2(x, index);
                bool isDry = KindAt(cell) == WaterCellKind.Dry;
                bool isByShallow = !isDry && HasShallowNear(cell);
                for (int i = 0; i < CellTexels * CellTexels; i++)
                {
                    var texel = new int2(i % CellTexels, i / CellTexels);
                    var place = cell + (texel + new float2(0.5f)) / CellTexels;
                    int at = (index * CellTexels + texel.y) * Width * CellTexels + x * CellTexels + texel.x;
                    Texels[at] = isDry ? default : new WaterTexel
                    {
                        Water = ToByte(Frayed(ShareAt(place, Edge.Reach, WaterCellKind.Covered), place)),
                        Shallow = isByShallow ? ToByte(ShareAt(place, Edge.ShallowReach, WaterCellKind.Shallow)) : (byte)0,
                    };
                }
            }
        }

        private bool HasShallowNear(int2 cell)
        {
            int reach = (int)math.ceil(Edge.ShallowReach);
            for (int y = -reach; y <= reach; y++)
            {
                for (int x = -reach; x <= reach; x++)
                {
                    if (KindAt(cell + new int2(x, y)) == WaterCellKind.Shallow)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>The share of cells of a kind, or one listed after it, among those whose middles are within reach of a place.</summary>
        private float ShareAt(float2 place, float reach, WaterCellKind least)
        {
            float all = 0f;
            float share = 0f;
            var from = (int2)math.ceil(place - 0.5f - reach);
            var to = (int2)math.floor(place - 0.5f + reach);
            for (int y = from.y; y <= to.y; y++)
            {
                for (int x = from.x; x <= to.x; x++)
                {
                    float left = math.max(0f, 1f - math.lengthsq(new float2(x, y) + 0.5f - place) / (reach * reach));
                    float weight = left * left;
                    all += weight;
                    share += KindAt(new int2(x, y)) >= least ? weight : 0f;
                }
            }

            return share / all;
        }

        /// <summary>The share with the noise that frays the shore, in patches along the screen; the farther from it the less, so the depth stays smooth.</summary>
        private float Frayed(float share, float2 place)
        {
            var pixel = new float2((place.x - place.y) * PlaceClumps.CellAside, (place.x + place.y) * PlaceClumps.CellAbove);
            return share + noise.cnoise(pixel / math.max((float2)Edge.PatchSize, 1f)) * Edge.PatchNoise * 4f * share * (1f - share);
        }

        private byte ToByte(float share)
        {
            return (byte)math.round(math.saturate(share) * byte.MaxValue);
        }

        private WaterCellKind KindAt(int2 cell)
        {
            var place = cell - Start;
            return math.all(place >= 0 & place < Size) ? Cells[place.y * Size.x + place.x] : WaterCellKind.Dry;
        }
    }
}
