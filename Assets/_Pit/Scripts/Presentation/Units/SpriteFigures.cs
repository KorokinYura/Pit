using System.Collections.Generic;
using UnityEngine;

namespace Pit.Presentation.Units
{
    /// <summary>
    /// What a sprite draws, as the mesh its import cut from the picture's pixels (SpriteMeshType.Tight), so that a point in the
    /// frame's empty part isn't on it. Sprite hands out copies of its arrays, so each figure is read once and kept: there are
    /// as many as frames of the content's art.
    /// </summary>
    public sealed class SpriteFigures
    {
        private readonly Dictionary<Sprite, Figure> _figures = new Dictionary<Sprite, Figure>();

        /// <summary>Whether a point of the sprite's own space (its pivot at zero, not mirrored) is on what it draws.</summary>
        public bool Contains(Sprite sprite, Vector2 point)
        {
            var figure = FigureOf(sprite);
            for (int i = 0; i < figure.Triangles.Length; i += 3)
            {
                var a = figure.Vertices[figure.Triangles[i]];
                var b = figure.Vertices[figure.Triangles[i + 1]];
                var c = figure.Vertices[figure.Triangles[i + 2]];
                if (IsInTriangle(point, a, b, c))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The highest point of what it draws, in the sprite's own space.</summary>
        public float TopOf(Sprite sprite)
        {
            return FigureOf(sprite).Top;
        }

        private Figure FigureOf(Sprite sprite)
        {
            if (!_figures.TryGetValue(sprite, out var figure))
            {
                figure = new Figure(sprite.vertices, sprite.triangles);
                _figures.Add(sprite, figure);
            }

            return figure;
        }

        /// <summary>On the same side of all three edges, or on one, whichever way round the corners go.</summary>
        private bool IsInTriangle(Vector2 point, Vector2 a, Vector2 b, Vector2 c)
        {
            float first = Side(point, a, b);
            float second = Side(point, b, c);
            float third = Side(point, c, a);
            bool isRight = first < 0f || second < 0f || third < 0f;
            bool isLeft = first > 0f || second > 0f || third > 0f;
            return !(isRight && isLeft);
        }

        /// <summary>Positive to the left of the line from one point to another, negative to its right.</summary>
        private float Side(Vector2 point, Vector2 from, Vector2 to)
        {
            return ((to.x - from.x) * (point.y - from.y)) - ((to.y - from.y) * (point.x - from.x));
        }

        private readonly struct Figure
        {
            public Figure(Vector2[] vertices, ushort[] triangles)
            {
                Vertices = vertices;
                Triangles = triangles;
                Top = float.MinValue;
                foreach (var vertex in vertices)
                {
                    Top = Mathf.Max(Top, vertex.y);
                }
            }

            public Vector2[] Vertices { get; }

            /// <summary>Three indices into <see cref="Vertices"/> for each.</summary>
            public ushort[] Triangles { get; }

            public float Top { get; }
        }
    }
}
