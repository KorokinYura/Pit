using System.Collections.Generic;
using NUnit.Framework;
using Pit.ContentAssets;
using UnityEngine;

namespace Pit.Tests.Support
{
    /// <summary>
    /// The short tufts drawn over a map's ground, read back from their mesh as the shader reads it: each kind (a submesh) with
    /// its material and its tufts' cells and colors, in the order they are drawn. Reading it checks that every vertex belongs to
    /// a tuft standing where the tilemap would draw it. For EditMode only: the graphics card alone keeps the mesh, and Unity gives
    /// its vertices back only in an editor that isn't playing.
    /// </summary>
    public sealed class DrawnTufts
    {
        private readonly List<Kind> _kinds = new List<Kind>();

        public DrawnTufts(LocationMap map)
        {
            var drawn = map.transform.Find("Tufts");
            if (drawn == null)
            {
                return;
            }

            Renderer = drawn.GetComponent<MeshRenderer>();
            Mesh = drawn.GetComponent<MeshFilter>().sharedMesh;
            var vertices = Mesh.vertices;
            var uvs = Mesh.uv;
            var colors = Mesh.colors;
            Assert.That(vertices, Is.Not.Empty, "a mesh that can be read");
            for (int i = 0; i < Mesh.subMeshCount; i++)
            {
                var kind = new Kind(Renderer.sharedMaterials[i]);
                _kinds.Add(kind);
                var frame = kind.Material.GetVector("_SpriteFrame");
                foreach (int vertex in Mesh.GetTriangles(i))
                {
                    Assert.That(Mesh.bounds.SqrDistance(vertices[vertex]), Is.LessThan(1e-8f), "in the bounds the camera culls by");
                    var foot = vertices[vertex] - new Vector3(uvs[vertex].x * frame.x - frame.z, uvs[vertex].y * frame.y - frame.w, 0f);
                    var place = map.Decor.LocalToCellInterpolated(foot) - map.Decor.tileAnchor;
                    var cell = Vector3Int.RoundToInt(place);
                    Assert.That(Vector3.Distance(place, cell), Is.LessThan(1e-3f), $"vertex {vertex} belongs to a cell's tuft");
                    if (kind.Cells.Count == 0 || kind.Cells[^1] != cell)
                    {
                        kind.Cells.Add(cell);
                        kind.Colors.Add(colors[vertex]);
                    }
                }
            }
        }

        /// <summary>Null when the map has no tufts drawn together.</summary>
        public MeshRenderer? Renderer { get; }

        public Mesh? Mesh { get; }

        public IReadOnlyList<Kind> Kinds => _kinds;

        /// <summary>The tufts of one tile.</summary>
        public sealed class Kind
        {
            public Kind(Material material)
            {
                Material = material;
            }

            public Material Material { get; }

            public List<Vector3Int> Cells { get; } = new List<Vector3Int>();

            /// <summary>Each tuft's color as the shader gets it, linear.</summary>
            public List<Color> Colors { get; } = new List<Color>();
        }
    }
}
