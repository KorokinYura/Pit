using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// Writes the mesh of one water: a diamond for each of its cells and its bank's. The shader finds a point's place in the
    /// picture by itself.
    /// </summary>
    [BurstCompile]
    internal struct BuildWaterMesh : IJob
    {
        public const int Corners = 4;
        public const int Indices = 6;

        /// <summary>The number of the water each cell of the Ground belongs to (<see cref="WaterCells.CopyNumbers"/>).</summary>
        [ReadOnly] public NativeArray<int> Numbers;
        /// <summary>The first cell of the Ground, and how many it has in a row.</summary>
        public int2 Start;
        public int Width;
        /// <summary>The water: its number, and the rectangle of its cells with its bank's, past the last one.</summary>
        public int Number;
        public int2 First;
        public int2 End;
        public float PixelsPerUnit;
        // Both lie in the mesh's one block of memory.
        [WriteOnly, NativeDisableContainerSafetyRestriction] public NativeArray<float3> Places;
        [WriteOnly, NativeDisableContainerSafetyRestriction] public NativeArray<uint> Order;

        public void Execute()
        {
            int diamond = 0;
            for (int y = First.y; y < End.y; y++)
            {
                for (int x = First.x; x < End.x; x++)
                {
                    if (Numbers[(y - Start.y) * Width + x - Start.x] == Number)
                    {
                        AddDiamond(diamond++, new int2(x, y));
                    }
                }
            }
        }

        /// <summary>Where a cell's lowest corner lies on the map (units).</summary>
        public float3 PlaceOf(int2 cell)
        {
            return new float3((cell.x - cell.y) * PlaceClumps.CellAside, (cell.x + cell.y) * PlaceClumps.CellAbove, 0f) / PixelsPerUnit;
        }

        private void AddDiamond(int diamond, int2 cell)
        {
            int corner = diamond * Corners;
            Places[corner] = PlaceOf(cell);
            Places[corner + 1] = PlaceOf(cell + new int2(0, 1));
            Places[corner + 2] = PlaceOf(cell + 1);
            Places[corner + 3] = PlaceOf(cell + new int2(1, 0));
            int index = diamond * Indices;
            Order[index] = (uint)corner;
            Order[index + 1] = (uint)corner + 1;
            Order[index + 2] = (uint)corner + 2;
            Order[index + 3] = (uint)corner;
            Order[index + 4] = (uint)corner + 2;
            Order[index + 5] = (uint)corner + 3;
        }
    }
}
