using System;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.Presentation.Units
{
    /// <summary>
    /// The drawn path of one character: a mesh of dashes and their shadows, the goal ring, and what the mesh was last built
    /// from. Plain data: <see cref="PathLines"/> builds and places it. Its arrays only grow, so a steady rebuild allocates
    /// nothing.
    /// </summary>
    public sealed class PathLine : IView
    {
        public PathLine(GameObject root, Mesh mesh, MeshRenderer renderer, SpriteRenderer ring)
        {
            Root = root;
            Mesh = mesh;
            Renderer = renderer;
            Ring = ring;
        }

        /// <summary>At the view root's origin: the mesh's vertices are in the view root's space.</summary>
        public GameObject Root { get; }

        public Mesh Mesh { get; }

        public MeshRenderer Renderer { get; }

        /// <summary>The goal ring, a child of <see cref="Root"/>; enabled only when the goal is the walk's end.</summary>
        public SpriteRenderer Ring { get; }

        public Vector3[] Vertices { get; private set; } = Array.Empty<Vector3>();

        public Color32[] Colors { get; private set; } = Array.Empty<Color32>();

        /// <summary>Six per quad slot of the arrays, the same for every build (two triangles of its four vertices).</summary>
        public int[] Indices { get; private set; } = Array.Empty<int>();

        /// <summary>The quads the arrays hold room for.</summary>
        public int Capacity => Vertices.Length / 4;

        /// <summary>The quads the mesh's buffers were sized for (and its index buffer filled to); 0 before the first upload.</summary>
        public int MeshCapacity { get; set; }

        /// <summary>The vertices of the last build: four per quad, a dash's shadow before the dash.</summary>
        public int VertexCount { get; set; }

        /// <summary>Whether the mesh was ever built since the view was taken.</summary>
        public bool IsBuilt { get; set; }

        /// <summary>The drawn feet the mesh was built from, in art pixels.</summary>
        public int2 Feet { get; set; }

        public int WaypointCount { get; set; }

        public float2 Goal { get; set; }

        /// <summary>The path search the waypoints came from (a repath may keep their count and goal).</summary>
        public uint SearchTick { get; set; }

        public bool HasRing { get; set; }

        /// <summary>Drawn in the selected character's color (All).</summary>
        public bool IsHighlighted { get; set; }

        /// <summary>
        /// The quads laid before the segment from the feet (those of the waypoints' own segments, which the feet do not
        /// change), or -1 when the last full build did not reach that segment.
        /// </summary>
        public int TailQuad { get; set; } = -1;

        /// <summary>How far from the goal the segment from the feet starts, in the last full build.</summary>
        public float TailFrom { get; set; }

        /// <summary>
        /// Makes room for <paramref name="quads"/> quads, keeping the arrays when they are big enough; a grown array keeps the
        /// quads built so far.
        /// </summary>
        public void Reserve(int quads)
        {
            if (Capacity >= quads)
            {
                return;
            }

            int capacity = Math.Max(quads, Capacity * 2);
            var vertices = Vertices;
            var colors = Colors;
            Vertices = new Vector3[capacity * 4];
            Colors = new Color32[capacity * 4];
            Array.Copy(vertices, Vertices, VertexCount);
            Array.Copy(colors, Colors, VertexCount);
            Indices = new int[capacity * 6];
            for (int quad = 0; quad < capacity; quad++)
            {
                int vertex = quad * 4;
                int index = quad * 6;
                Indices[index] = vertex;
                Indices[index + 1] = vertex + 2;
                Indices[index + 2] = vertex + 1;
                Indices[index + 3] = vertex;
                Indices[index + 4] = vertex + 3;
                Indices[index + 5] = vertex + 2;
            }
        }

        /// <summary>Forgets the last build, so the next frame builds the mesh anew (a view just taken from the pool).</summary>
        public void Forget()
        {
            IsBuilt = false;
            VertexCount = 0;
            TailQuad = -1;
            Ring.enabled = false;
        }
    }
}
