using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using UnityEngine;

namespace Pit.Tests.Support
{
    /// <summary>
    /// The meadows drawn on a map, read back from their strips' meshes as the shader reads them, in art pixels (64 to a unit).
    /// Reading checks that every clump is one upright quad within its strip's bounds. For EditMode only, as
    /// <see cref="DrawnTufts"/>.
    /// </summary>
    public sealed class DrawnMeadows
    {
        private const float PixelsPerUnit = 64f;
        // The wind may move a clump's row out of its place by a part of a pixel more than its quad leans.
        private const int Spare = 1;

        private readonly List<Strip> _near = new List<Strip>();
        private readonly List<Strip> _wide = new List<Strip>();

        public DrawnMeadows(LocationMap map)
        {
            var root = map.transform.Find("Meadows");
            Root = root != null ? root.gameObject : null;
            if (root == null)
            {
                return;
            }

            foreach (Transform meadow in root)
            {
                Read(meadow, "Near", _near);
                Read(meadow, "Wide", _wide);
                Count++;
            }
        }

        /// <summary>Null when the map has no meadow.</summary>
        public GameObject? Root { get; }

        /// <summary>How many meadows are built, in one height or both.</summary>
        public int Count { get; }

        /// <summary>The strips drawn from near, whether they are on now or not, in the order they were built.</summary>
        public IReadOnlyList<Strip> Near => _near;

        /// <summary>The higher strips of the wide zoom.</summary>
        public IReadOnlyList<Strip> Wide => _wide;

        /// <summary>Every clump drawn from near.</summary>
        public List<Clump> Clumps => _near.SelectMany(strip => strip.Clumps).ToList();

        private void Read(Transform meadow, string height, List<Strip> strips)
        {
            var built = meadow.Find(height);
            if (built == null)
            {
                return;
            }

            foreach (var renderer in built.GetComponentsInChildren<MeshRenderer>(true))
            {
                strips.Add(new Strip(meadow.gameObject, renderer, ReadClumps(renderer.GetComponent<MeshFilter>().sharedMesh)));
            }
        }

        private List<Clump> ReadClumps(Mesh mesh)
        {
            var vertices = mesh.vertices;
            var colors = mesh.colors;
            var places = new List<Vector2>();
            var sprites = new List<Vector4>();
            var sizes = new List<Vector2>();
            mesh.GetUVs(0, places);
            mesh.GetUVs(1, sprites);
            mesh.GetUVs(2, sizes);
            var clumps = new List<Clump>();
            var triangles = mesh.GetTriangles(0);
            Assert.That(vertices, Is.Not.Empty, "a strip without a clump has no mesh");
            Assert.That(triangles, Has.Length.EqualTo(vertices.Length / 4 * 6));
            for (int i = 0; i < triangles.Length; i += 6)
            {
                var quad = Enumerable.Range(i, 6).Select(corner => triangles[corner]).Distinct().ToArray();
                Assert.That(quad, Has.Length.EqualTo(4));
                var sprite = sprites[quad[0]];
                float height = sizes[quad[0]].x;
                Assert.That(quad.Select(corner => places[corner].x).Distinct(), Is.EquivalentTo(new[] { (float)-Spare, sprite.z + Spare }));
                Assert.That(quad.Select(corner => places[corner].y).Distinct(), Is.EquivalentTo(new[] { 0f, height }));
                Vector2 foot = default;
                foreach (int corner in quad)
                {
                    foot = (Vector2)vertices[corner] * PixelsPerUnit - places[corner] + new Vector2(sizes[corner].y, 0f);
                    Assert.That(Vector2.Distance(foot, Vector2Int.RoundToInt(foot)), Is.LessThan(1e-3f), "on the art's pixels");
                    Assert.That(mesh.bounds.SqrDistance(vertices[corner]), Is.LessThan(1e-8f), "in the bounds the camera culls by");
                    Assert.That((sprites[corner], sizes[corner]), Is.EqualTo((sprite, sizes[quad[0]])), "one clump");
                }

                clumps.Add(new Clump(Vector2Int.RoundToInt(foot), new RectInt((int)sprite.x, (int)sprite.y, (int)sprite.z, (int)sprite.w), (int)height, colors[quad[0]]));
            }

            return clumps;
        }

        /// <summary>A strip and its clumps in the order they are drawn.</summary>
        public sealed class Strip
        {
            public Strip(GameObject meadow, MeshRenderer renderer, List<Clump> clumps)
            {
                Meadow = meadow;
                Renderer = renderer;
                Clumps = clumps;
            }

            public GameObject Meadow { get; }

            public MeshRenderer Renderer { get; }

            public Mesh Mesh => Renderer.GetComponent<MeshFilter>().sharedMesh;

            public List<Clump> Clumps { get; }

            /// <summary>The height on the map it is sorted by.</summary>
            public float SortHeight => Mesh.bounds.center.y * PixelsPerUnit;
        }

        /// <summary>One clump: its foot on the map, its sprite's place on the sheet and the height it is drawn at.</summary>
        public readonly struct Clump
        {
            public readonly Vector2Int Foot;
            public readonly RectInt Sprite;
            public readonly int Height;
            public readonly Color Tint;

            public Clump(Vector2Int foot, RectInt sprite, int height, Color tint)
            {
                Foot = foot;
                Sprite = sprite;
                Height = height;
                Tint = tint;
            }

            /// <summary>The share of its sprite's height it has.</summary>
            public float Share => (float)Height / Sprite.height;

            /// <summary>Where it stands in cells; its roots are four pixels deep.</summary>
            public Vector2 Place
            {
                get
                {
                    float across = Foot.x / 32f;
                    float up = (Foot.y + 2) / 16f;
                    return new Vector2((up + across) * 0.5f, (up - across) * 0.5f);
                }
            }

            public Vector3Int Cell => Vector3Int.FloorToInt((Vector3)Place);
        }
    }
}
