using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pit.Tests.Support
{
    /// <summary>The pixels of a sprite that show, read from its file: a shipped texture can't be read.</summary>
    public sealed class OpaquePixels
    {
        /// <summary>The boots of a figure about 50 pixels high.</summary>
        public const int FeetPixels = 10;
        /// <summary>In cells; the tallest tree reaches no farther up the screen.</summary>
        private const int FarthestCover = 12;

        private readonly Dictionary<Sprite, HashSet<Vector2Int>> _known = new Dictionary<Sprite, HashSet<Vector2Int>>();

        /// <summary>Counted from the sprite's pivot, the same set each time.</summary>
        public HashSet<Vector2Int> Of(Sprite sprite)
        {
            if (_known.TryGetValue(sprite, out var pixels))
            {
                return pixels;
            }

            Assert.That(sprite.pixelsPerUnit, Is.EqualTo(64f), sprite.name);
            pixels = new HashSet<Vector2Int>();
            var picture = new Texture2D(2, 2);
            try
            {
                Assert.That(picture.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(sprite))), Is.True, sprite.name);
                var rect = sprite.rect;
                var colors = picture.GetPixels((int)rect.x, (int)rect.y, (int)rect.width, (int)rect.height);
                for (int i = 0; i < colors.Length; i++)
                {
                    if (colors[i].a > 0.5f)
                    {
                        pixels.Add(new Vector2Int(i % (int)rect.width, i / (int)rect.width) - Vector2Int.RoundToInt(sprite.pivot));
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(picture);
            }

            _known.Add(sprite, pixels);
            return pixels;
        }

        /// <summary>The painted wall tiles nearer to the viewer than somebody on this cell and near enough to cover them, for <see cref="CoveredBy"/>.</summary>
        public IEnumerable<(Vector3Int Cell, Sprite Wall, Vector2Int CellsAway)> WallsBefore(Tilemap walls, Vector2Int stander)
        {
            foreach (var cell in walls.cellBounds.allPositionsWithin)
            {
                var cellsAway = (Vector2Int)cell - stander;
                var wall = walls.GetSprite(cell);
                if (wall != null && cellsAway.x + cellsAway.y < 0 && Mathf.Max(Mathf.Abs(cellsAway.x), Mathf.Abs(cellsAway.y)) <= FarthestCover)
                {
                    yield return (cell, wall, cellsAway);
                }
            }
        }

        /// <summary>
        /// Those of the pixels, counted from the feet of somebody on this cell, whichever way they look, that a painted wall tile
        /// nearer to the viewer covers.
        /// </summary>
        public HashSet<Vector2Int> CoveredBy(Sprite wall, Vector2Int cellsAway, IEnumerable<Vector2Int> pixels)
        {
            // A cell is 64 pixels wide and 32 high.
            var shift = new Vector2Int((cellsAway.x - cellsAway.y) * 32, (cellsAway.x + cellsAway.y) * 16);
            var opaque = Of(wall);
            var covered = new HashSet<Vector2Int>();
            foreach (var pixel in pixels)
            {
                if (opaque.Contains(pixel - shift) || opaque.Contains(new Vector2Int(-pixel.x, pixel.y) - shift))
                {
                    covered.Add(pixel);
                }
            }

            return covered;
        }
    }
}
