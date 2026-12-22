using System;
using UnityEngine;

namespace Pit.ContentAssets
{
    /// <summary>How a class or an enemy is drawn: its body's clips, the attack frame the hit lands on, a tint, its shadow's width and its swing's trail.</summary>
    [Serializable]
    public sealed class BodyLook
    {
        public SpriteClip Idle = new SpriteClip();
        public SpriteClip Walk = new SpriteClip();
        public SpriteClip Attack = new SpriteClip();
        public SpriteClip Die = new SpriteClip();
        [Tooltip("The frame of the attack clip (from 0) shown when the hit lands; inside the attack clip.")]
        [Min(0)]
        public int AttackHitFrame;
        [Tooltip("Multiplies the body's colors; white draws the sprites as they are.")]
        public Color Tint = Color.white;
        [Tooltip("Width of the shadow under the standing unit, in world units (map art px / 64, so 1 is a map tile's width): about as wide as the drawn body, not its frame. Its height keeps the shadow sprite's proportions.")]
        [Min(0f)]
        public float ShadowWidth;
        [Tooltip("The trail an enemy's swing leaves when it lands; None for a beast. Not used for a character: its weapon has its own (GearLook.Trail).")]
        public SwingTrail Trail;

        /// <summary>The attack clip is complete and <see cref="AttackHitFrame"/> is one of its frames.</summary>
        public bool IsAttackComplete => Attack.IsComplete && AttackHitFrame >= 0 && AttackHitFrame < Attack.Frames.Length;
    }
}
