using System;
using UnityEngine;

namespace Pit.ContentAssets
{
    /// <summary>The clip of one motion of a body or of a piece of gear, and the frames of a body's its blows land on.</summary>
    [Serializable]
    public sealed class SwingClip
    {
        public SwingMotion Motion;
        public SpriteClip Clip = new SpriteClip();
        [Tooltip("A body's: the frames of the clip (from 0) shown when its blows land, rising. The frame before the first one holds through a long wind-up. Gear leaves it empty: it plays the body's frames.")]
        public int[] HitFrames = Array.Empty<int>();

        /// <summary>A body can play it: the clip is complete, and at least one hit frame lies in it, each after the one before.</summary>
        public bool IsComplete => Clip.IsComplete && HitFrames.Length > 0 && AreHitFramesInOrder();

        private bool AreHitFramesInOrder()
        {
            int before = -1;
            foreach (int frame in HitFrames)
            {
                if (frame <= before || frame >= Clip.Frames.Length)
                {
                    return false;
                }

                before = frame;
            }

            return true;
        }
    }
}
