using System;
using UnityEngine;

namespace Pit.ContentAssets
{
    /// <summary>
    /// What a landed area shows, or a light on a unit, played once: a part that lies on the ground, and strips that stand on it one behind another, so
    /// that a unit in the middle of the area is drawn before the far strips and behind the near ones. Either may be missing.
    /// </summary>
    [Serializable]
    public sealed class AreaClip
    {
        [Tooltip("Lies on the ground, under loot, shadows, units and bodies. Pivot at the area's middle, a cone's at the user's feet. Empty: nothing lies there.")]
        public Sprite[] Ground = Array.Empty<Sprite>();
        [Tooltip("The standing parts, the far ones first. Empty: nothing stands, as in a wave that runs over the floor.")]
        public AreaStrip[] Strips = Array.Empty<AreaStrip>();
        [Tooltip("How fast all parts play, in step.")]
        [Min(0.01f)]
        public float FramesPerSecond = 20f;

        /// <summary>Nothing filled in: a skill without an area.</summary>
        public bool IsEmpty => Ground.Length == 0 && Strips.Length == 0;

        /// <summary>
        /// At least one part, all parts equally long and without a missing frame, and a positive frame rate. It looks through every
        /// frame, so whoever asks often keeps the answer.
        /// </summary>
        public bool IsComplete
        {
            get
            {
                int length = Ground.Length > 0 || Strips.Length == 0 ? Ground.Length : Strips[0].Frames.Length;
                if (length == 0 || FramesPerSecond <= 0f || (Ground.Length > 0 && !IsWhole(Ground, length)))
                {
                    return false;
                }

                foreach (var strip in Strips)
                {
                    if (!IsWhole(strip.Frames, length))
                    {
                        return false;
                    }
                }

                return true;
            }
        }

        private bool IsWhole(Sprite[] frames, int length)
        {
            // Unity's null check: it also catches a reference to a deleted sprite.
            return frames.Length == length && Array.TrueForAll(frames, frame => frame != null);
        }
    }
}
