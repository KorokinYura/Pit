using UnityEngine;

namespace Pit.Presentation.PixelFont
{
    /// <summary>
    /// The screen's pixel grid as the camera shows it, in the view root's space: what keeps a pixel font whole in the
    /// world (the damage numbers, the loot's names) and the crit's shake (<see cref="Follow.CameraShake"/>) on whole pixels.
    /// The camera moves and zooms after them, so the grid is a frame old then: while it moves, where between two pixels a
    /// text stands is off; on the frame of a zoom step, the size is too. The camera and the view root are neither turned nor
    /// scaled.
    /// </summary>
    public readonly struct ScreenPixels
    {
        // Glyph edges lie on whole or half pixels from their text's place (an odd width is centered), and an edge on the
        // middle of a pixel is drawn to either side of it by rounding noise. A quarter keeps both kinds off it.
        private const float OffCenter = 0.25f;

        private readonly Vector3 _origin;
        private readonly float _perUnit;

        public ScreenPixels(Camera camera, Transform viewRoot)
        {
            _origin = camera.transform.position - viewRoot.position;
            // A minimized window has no pixels.
            _perUnit = Mathf.Max(camera.pixelHeight, 1) / (2f * camera.orthographicSize);
        }

        /// <summary>The screen pixels, not whole, that a length in world units covers.</summary>
        public float Count(float length)
        {
            return length * _perUnit;
        }

        /// <summary>The length in world units of so many screen pixels.</summary>
        public float Length(float pixels)
        {
            return pixels / _perUnit;
        }

        /// <summary>The whole screen pixels, at least one, of a font pixel at which letters (one em) are nearest to a height in world units.</summary>
        public int PerFontPixel(float letterHeight, float fontPixels)
        {
            return Mathf.Max(1, Mathf.RoundToInt(Count(letterHeight) / fontPixels));
        }

        /// <summary>The nearest place, in the view root's space, where glyphs of whole pixels are drawn evenly.</summary>
        public Vector3 Settle(Vector3 position)
        {
            return new Vector3(Settle(position.x, _origin.x), Settle(position.y, _origin.y), position.z);
        }

        private float Settle(float position, float origin)
        {
            return origin + (Mathf.Round((position - origin) * _perUnit - OffCenter) + OffCenter) / _perUnit;
        }
    }
}
