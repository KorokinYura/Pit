using Unity.Mathematics;
using UnityEngine;

namespace Pit.Tests.Support
{
    /// <summary>The ground a pixel of a tile's picture is drawn over, as a click on it is read: ToLocal of its place on the screen.</summary>
    public sealed class DrawnGround
    {
        /// <param name="cell">Where the tile lies: its pivot is in the middle of it.</param>
        /// <param name="pixel">From the picture's upper left corner, right and down.</param>
        public float2 Of(Sprite sprite, int2 cell, int2 pixel)
        {
            var right = (pixel.x - sprite.pivot.x) / sprite.pixelsPerUnit;
            var up = (sprite.rect.height - pixel.y - sprite.pivot.y) / sprite.pixelsPerUnit;
            return (float2)cell + 0.5f + new float2((2f * up) + right, (2f * up) - right);
        }
    }
}
