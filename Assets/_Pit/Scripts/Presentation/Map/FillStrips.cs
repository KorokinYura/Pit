using System.Runtime.InteropServices;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// Writes a mesh for each strip: a quad for each of its clumps, as Plant.shader's grass reads them (<see cref="Corner"/>),
    /// in the clumps' order, the farthest first.
    /// </summary>
    [BurstCompile]
    internal struct FillStrips : IJobParallelFor
    {
        // A row of a clump is moved by whole pixels, its quad by parts of one: with one more on each side no pixel is lost.
        private const int Spare = 1;
        // Where a strip is sorted in its band: a quarter of the band and this far (pixels) below the far edge, so a near one in its
        // middle and a wide one above it. The grass that roots higher up is drawn over whom it stands behind, and pressing it down
        // helps against that; whoever stands higher up has the grass at its feet drawn behind it, and nothing helps against that.
        // No whole number: on an exact tie with a foot in the middle of a cell the order is anyone's.
        private const float SortBelow = 4.25f;

        [ReadOnly] public NativeArray<MeadowClump> Clumps;

        /// <summary>Each sprite's place on the sheet in pixels: left, bottom, width and height.</summary>
        [ReadOnly] public NativeArray<int4> Sprites;
        [ReadOnly] public NativeArray<MeadowStrip> Strips;

        /// <summary><see cref="Corner"/>, attribute by attribute.</summary>
        [ReadOnly] public NativeArray<VertexAttributeDescriptor> Layout;
        public float PixelsPerUnit;

        /// <summary>The height of the highest clump, and how far the wind may move its tip.</summary>
        public float Highest;

        /// <inheritdoc cref="Highest"/>
        public float FarthestLean;
        public Mesh.MeshDataArray Meshes;

        /// <summary>Each mesh's bounds: around everything the wind may do, their middle where the strip is sorted.</summary>
        [WriteOnly] public NativeArray<Bounds> Bounds;

        public void Execute(int index)
        {
            var strip = Strips[index];
            var mesh = Meshes[index];
            mesh.SetVertexBufferParams(strip.Count * 4, Layout);
            mesh.SetIndexBufferParams(strip.Count * 6, IndexFormat.UInt16);
            var corners = mesh.GetVertexData<Corner>();
            var indices = mesh.GetIndexData<ushort>();
            float left = float.MaxValue;
            float right = float.MinValue;
            for (int i = 0; i < strip.Count; i++)
            {
                var clump = Clumps[strip.First + i];
                float aside = Sprites[clump.Sprite].z * 0.5f + Spare + FarthestLean;
                left = math.min(left, clump.Foot.x - aside);
                right = math.max(right, clump.Foot.x + aside);
                AddQuad(corners, indices, i, clump);
            }

            float middle = strip.Bottom + strip.Height * 0.75f - SortBelow;
            // The bounds reach as far down as up: past the band's near edge.
            float above = math.max(strip.Bottom + strip.Height + Highest - middle, strip.Height);
            var center = new float3((left + right) * 0.5f, middle, 0f) / PixelsPerUnit;
            var size = new float3(right - left, 2f * above, 0f) / PixelsPerUnit;
            Bounds[index] = new Bounds(center, size);
            mesh.subMeshCount = 1;
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, strip.Count * 6) { vertexCount = strip.Count * 4 }, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
        }

        private void AddQuad(NativeArray<Corner> corners, NativeArray<ushort> indices, int quad, in MeadowClump clump)
        {
            var sprite = Sprites[clump.Sprite];
            float pivot = sprite.z * 0.5f;
            int vertex = quad * 4;
            for (int i = 0; i < 4; i++)
            {
                var place = new float2((i & 1) == 0 ? -Spare : sprite.z + Spare, (i >> 1) * clump.Height);
                corners[vertex + i] = new Corner
                {
                    Position = new float3((clump.Foot + place - new float2(pivot, 0f)) / PixelsPerUnit, 0f),
                    Tint = clump.Tint,
                    Place = new half2(place),
                    Sprite = new half4(sprite),
                    HeightAndPivot = new half2(new float2(clump.Height, pivot)),
                };
            }

            int index = quad * 6;
            indices[index] = (ushort)vertex;
            indices[index + 1] = (ushort)(vertex + 2);
            indices[index + 2] = (ushort)(vertex + 1);
            indices[index + 3] = (ushort)(vertex + 1);
            indices[index + 4] = (ushort)(vertex + 2);
            indices[index + 5] = (ushort)(vertex + 3);
        }

        /// <summary>A quad's corner in the mesh: position, color and texture coordinates 0 to 2. Whole numbers of pixels, exact in half precision up to 2048.</summary>
        [StructLayout(LayoutKind.Sequential)]
        public struct Corner
        {
            public float3 Position;
            public Color32 Tint;

            /// <summary>In pixels from the lower left of the clump as it is drawn, so its foot can be found from the position.</summary>
            public half2 Place;

            /// <summary>The clump's place on the sheet: left, bottom, width and height.</summary>
            public half4 Sprite;

            /// <summary>The height it is drawn at, and its foot's distance from its left side.</summary>
            public half2 HeightAndPivot;
        }
    }
}
