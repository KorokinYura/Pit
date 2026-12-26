using System;
using Pit.ContentAssets;
using UnityEngine;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// The water around the feet of bodies of one size: a patch that hides them, fraying into streaks past the body, and a broken
    /// ring of foam in front of the body where the water meets it, both with the pivot at the soles. How deep such a body wades is how
    /// high the patch is drawn, so it is never scaled; it is moved only to a body's own lowest sole (<c>WaterSteps</c>).
    /// </summary>
    [Serializable]
    public sealed class WadeClips
    {
        [Tooltip("The patch of water, gray, in the color of the water's shallows. As many frames as Ring, played with it.")]
        public SpriteClip Patch = new SpriteClip();
        [Tooltip("The ring, white, colored by the water's Foam. A loop, on scaled time; its frame rate is the pair's.")]
        public SpriteClip Ring = new SpriteClip();

        /// <summary>How far over the soles the patch covers, in the view; all its frames are alike.</summary>
        public float Height => Patch.Frames[0].bounds.max.y;

        /// <summary>Both filled in, frame for frame.</summary>
        public bool IsComplete => Patch.IsComplete && Ring.IsComplete && Patch.Frames.Length == Ring.Frames.Length;
    }
}
