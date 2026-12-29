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
        [Tooltip("A body's: the frames of the clip (from 0) shown when its blows land, rising. Gear leaves it empty: it plays the body's frames.")]
        public int[] HitFrames = Array.Empty<int>();
        [Tooltip("A body's: the first frame of the part that goes round while the wind-up to the first blow lasts longer than the clip; a shorter one skips the part. At least one frame lies before it. Gear leaves it at 0.")]
        public int HeldFrom;
        [Tooltip("How many frames that part has, all before the first hit frame; 0 for a clip without one, whose frames share the wind-up evenly.")]
        public int HeldCount;

        /// <summary>A body can play it: the clip is complete, and at least one hit frame lies in it, each after the one before, and what is held lies between its first frame and its first blow.</summary>
        public bool IsComplete => Clip.IsComplete && HitFrames.Length > 0 && AreHitFramesInOrder() && IsHeldPartBeforeTheBlow();

        private bool IsHeldPartBeforeTheBlow() => HeldCount == 0 || (HeldCount > 0 && HeldFrom > 0 && HeldFrom + HeldCount <= HitFrames[0]);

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
