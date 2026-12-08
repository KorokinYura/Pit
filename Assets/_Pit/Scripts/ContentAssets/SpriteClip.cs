using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace Pit.ContentAssets
{
    /// <summary>
    /// One animation of a body: its frames, drawn from the front facing right (facing left is their mirror image),
    /// played at <see cref="FramesPerSecond"/>.
    /// </summary>
    [Serializable]
    public sealed class SpriteClip
    {
        [Tooltip("Frames seen from the front (three-quarters toward the viewer), facing right, pivot at the feet.")]
        [FormerlySerializedAs("Front")]
        public Sprite[] Frames = Array.Empty<Sprite>();
        [Min(0.01f)]
        public float FramesPerSecond = 8f;

        /// <summary>At least one frame, none missing, and a positive frame rate.</summary>
        public bool IsComplete => Frames.Length > 0 && FramesPerSecond > 0f && AllSet(Frames);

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
