using System;
using UnityEngine;

namespace Pit.ContentAssets
{
    /// <summary>
    /// One animation of a body: its frames as seen from the front and from the back (both drawn facing right; the left
    /// directions are mirrored), played at <see cref="FramesPerSecond"/>.
    /// </summary>
    [Serializable]
    public sealed class SpriteClip
    {
        [Tooltip("Frames seen from the front (the unit walks toward the viewer), facing right, pivot at the feet.")]
        public Sprite[] Front = Array.Empty<Sprite>();
        [Tooltip("Frames seen from the back, as many as the front ones.")]
        public Sprite[] Back = Array.Empty<Sprite>();
        [Min(0.01f)]
        public float FramesPerSecond = 8f;

        /// <summary>At least one frame, as many back frames as front ones, none missing, and a positive frame rate.</summary>
        public bool IsComplete => Front.Length > 0 && Back.Length == Front.Length && FramesPerSecond > 0f && AllSet(Front) && AllSet(Back);

        private bool AllSet(Sprite[] frames)
        {
            foreach (var frame in frames)
            {
                // Unity's null check: it also catches a reference to a deleted sprite.
                if (frame == null)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
