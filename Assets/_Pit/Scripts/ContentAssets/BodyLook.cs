using System;
using System.Collections.Generic;
using UnityEngine;

namespace Pit.ContentAssets
{
    /// <summary>
    /// How a class, an enemy or a character's body with one kind of weapon in its hands is drawn: its clips, a swing for each motion
    /// it has, the frame it is measured by, a tint, its shadow's width and its swing's trail.
    /// </summary>
    [Serializable]
    public sealed class BodyLook
    {
        public SpriteClip Idle = new SpriteClip();
        [Tooltip("How it stands in a fight: for PresentationConfig.ReadySeconds after its last swing's impact or cancel. Empty: it stands idle.")]
        public SpriteClip Ready = new SpriteClip();
        [Tooltip("How it takes a blow on its shield, in the set Dual how its two swords turn one aside. Empty: it shows none.")]
        public SpriteClip Block = new SpriteClip();
        public SpriteClip Walk = new SpriteClip();
        public SpriteClip Die = new SpriteClip();
        [Tooltip("One clip for each motion it has. Strike is needed: it is played for a skill whose motion isn't here.")]
        public List<SwingClip> Swings = new List<SwingClip>();
        [Tooltip("What a click hits, and what the health bar, a sign over the head, the hit effects and tall grass measure the body by: world units from the feet. Empty: the first idle frame's bounds.")]
        public Rect Frame;
        [Tooltip("Multiplies the body's colors; white draws the sprites as they are.")]
        public Color Tint = Color.white;
        [Tooltip("Width of the shadow under the standing unit, in world units (map art px / 64, so 1 is a map tile's width): about as wide as the drawn body, not its frame. Its height keeps the shadow sprite's proportions.")]
        [Min(0f)]
        public float ShadowWidth;
        [Tooltip("The trail an enemy's swing leaves when it lands; None for a beast. Not used for a character: its weapon has its own (GearLook.Trail).")]
        public SwingTrail Trail;

        /// <summary><see cref="Frame"/>, or the first idle frame's bounds when it is empty; for a look with an idle.</summary>
        public Rect MeasuredFrame
        {
            get
            {
                if (Frame.width > 0f && Frame.height > 0f)
                {
                    return Frame;
                }

                var bounds = Idle.Frames[0].bounds;
                return new Rect(bounds.min, bounds.size);
            }
        }

        /// <summary>The swing of a motion; null when the look has none.</summary>
        public SwingClip? SwingOf(SwingMotion motion)
        {
            foreach (var swing in Swings)
            {
                if (swing.Motion == motion)
                {
                    return swing;
                }
            }

            return null;
        }
    }
}
